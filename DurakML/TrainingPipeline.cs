namespace DurakML;

/// <summary>
/// Orchestrates the full training pipeline for policy networks.
/// Combines data collection, training, and evaluation.
/// </summary>
public class TrainingPipeline
{
    private PolicyNetwork _network;
    private TrainingDataset _trainingData;
    private EvaluationMetrics _metrics;
    private Random _random;
    public string Name { get; set; }

    public TrainingPipeline(PolicyNetwork network, string name = "Pipeline", int seed = 0)
    {
        _network = network;
        _trainingData = new TrainingDataset();
        _metrics = new EvaluationMetrics(name, new List<string> { network.Name });
        _random = seed == 0 ? new Random() : new Random(seed);
        Name = name;
    }

    /// <summary>
    /// Run one complete iteration of the pipeline: collect data, train, evaluate.
    /// </summary>
    public TrainingIterationResults RunIteration(
        int mctsGamesToCollect = 10,
        int mctsSimulationsPerMove = 100,
        int trainingEpochs = 5,
        double learningRate = 0.001,
        int batchSize = 32,
        int evaluationGames = 20)
    {
        Console.WriteLine($"\n{'='.ToString().PadRight(60, '=')}");
        Console.WriteLine($"Iteration {_network.Generation + 1} of Training Pipeline");
        Console.WriteLine($"{'='.ToString().PadRight(60, '=')}");

        var iterationResults = new TrainingIterationResults { IterationNumber = _network.Generation + 1 };

        // Phase 1: Collect training data using MCTS
        Console.WriteLine("\n[Phase 1/4] Collecting training data from MCTS...");
        var startTime = DateTime.Now;
        
        var collector = new DataCollector(seed: _network.Generation);
        collector.CollectFromMultipleGames(mctsGamesToCollect, mctsSimulationsPerMove);
        _trainingData = collector.GetDataset();

        iterationResults.DataCollectionTime = (DateTime.Now - startTime).TotalSeconds;
        iterationResults.CollectedSamples = _trainingData.SampleCount;
        Console.WriteLine($"? Collected {_trainingData.SampleCount} training samples in {iterationResults.DataCollectionTime:F2}s");

        // Phase 2: Split data into train and validation sets
        Console.WriteLine("\n[Phase 2/4] Preparing training and validation sets...");
        var (trainData, valData) = _trainingData.Split(trainRatio: 0.8, random: _random);
        Console.WriteLine($"? Train: {trainData.SampleCount} samples, Validation: {valData.SampleCount} samples");

        // Phase 3: Train the network
        Console.WriteLine($"\n[Phase 3/4] Training network ({trainingEpochs} epochs)...");
        startTime = DateTime.Now;

        double initialValidationLoss = _network.ComputeBatchLoss(
            trainData.GetAllSamples().Select(s => s.State).ToArray(),
            trainData.GetAllSamples().Select(s => s.Target).ToArray());

        for (int epoch = 0; epoch < trainingEpochs; epoch++)
        {
            int batchesThisEpoch = (trainData.SampleCount + batchSize - 1) / batchSize;

            for (int batch = 0; batch < batchesThisEpoch; batch++)
            {
                var (states, targets) = trainData.GetRandomBatch(batchSize, _random);
                _network.TrainBatch(states, targets, learningRate);
            }

            // Compute validation loss
            var allSamples = valData.GetAllSamples();
            if (allSamples.Count > 0)
            {
                var (valStates, valTargets) = valData.GetRandomBatch(Math.Min(32, valData.SampleCount), _random);
                double validationLoss = _network.ComputeBatchLoss(valStates, valTargets);
                iterationResults.ValidationLosses.Add(validationLoss);
                
                if ((epoch + 1) % Math.Max(1, trainingEpochs / 3) == 0 || epoch == trainingEpochs - 1)
                {
                    Console.WriteLine($"  Epoch {epoch + 1}/{trainingEpochs}: Loss = {validationLoss:F4}");
                }
            }
        }

        iterationResults.TrainingTime = (DateTime.Now - startTime).TotalSeconds;
        double finalValidationLoss = iterationResults.ValidationLosses.Count > 0 
            ? iterationResults.ValidationLosses[^1] 
            : 0;

        Console.WriteLine($"? Training completed in {iterationResults.TrainingTime:F2}s");
        Console.WriteLine($"  Initial Loss: {initialValidationLoss:F4} ? Final Loss: {finalValidationLoss:F4}");

        // Phase 4: Evaluate the trained network
        Console.WriteLine($"\n[Phase 4/4] Evaluating trained network ({evaluationGames} games)...");
        startTime = DateTime.Now;

        var evaluationResults = EvaluateNetwork(evaluationGames);
        iterationResults.EvaluationResults = evaluationResults;
        iterationResults.EvaluationTime = (DateTime.Now - startTime).TotalSeconds;

        Console.WriteLine($"? Evaluation completed in {iterationResults.EvaluationTime:F2}s");
        Console.WriteLine($"  Win Rate: {evaluationResults.GetWinRate(0):P2}");
        Console.WriteLine($"  Average Ranking: {evaluationResults.GetAverageRanking(0):F2}");

        // Update network generation
        _network.Generation++;

        // Record metrics
        _metrics.RecordIteration(_network.Generation, evaluationResults);

        Console.WriteLine($"\n{'='.ToString().PadRight(60, '=')}");
        Console.WriteLine($"Iteration Summary:");
        Console.WriteLine($"  Total Time: {iterationResults.TotalTime:F2}s");
        Console.WriteLine($"  Data Collection: {iterationResults.DataCollectionTime:F2}s");
        Console.WriteLine($"  Training: {iterationResults.TrainingTime:F2}s");
        Console.WriteLine($"  Evaluation: {iterationResults.EvaluationTime:F2}s");
        Console.WriteLine($"{'='.ToString().PadRight(60, '=')}");

        return iterationResults;
    }

    /// <summary>
    /// Evaluate network against different opponents.
    /// </summary>
    private GameSimulationResults EvaluateNetwork(int gameCount)
    {
        var factories = new List<Func<int, Player>>
        {
            idx => new PolicyNetworkPlayer(_network, idx, $"Network_{idx}"),
            idx => new ConservativePlayer(idx, $"Conservative_{idx}"),
            idx => new PassivePlayer(idx, $"Passive_{idx}")
        };

        var names = new List<string> { "Network", "Conservative", "Passive" };
        var simulator = new GameSimulator(factories, names);
        simulator.RunGamesParallel(gameCount, startSeed: _network.Generation * 1000);

        return simulator.GetResults();
    }

    /// <summary>
    /// Run multiple training iterations.
    /// </summary>
    public List<TrainingIterationResults> TrainMultipleIterations(
        int iterations,
        int mctsGamesToCollect = 5,
        int mctsSimulationsPerMove = 100,
        int trainingEpochs = 3,
        double learningRate = 0.001)
    {
        var results = new List<TrainingIterationResults>();

        for (int i = 0; i < iterations; i++)
        {
            var iterResult = RunIteration(
                mctsGamesToCollect,
                mctsSimulationsPerMove,
                trainingEpochs,
                learningRate,
                batchSize: 32,
                evaluationGames: 10);

            results.Add(iterResult);

            // Save network after each iteration
            string filename = $"{Name}_iteration_{_network.Generation:D3}.bin";
            _network.Save(filename);
            Console.WriteLine($"\n? Network saved to {filename}");
        }

        return results;
    }

    /// <summary>
    /// Get overall training metrics.
    /// </summary>
    public EvaluationMetrics GetMetrics() => _metrics;

    public string GetSummary()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(_metrics.GetSummary());
        sb.AppendLine(_metrics.GetTrendAnalysis());
        return sb.ToString();
    }
}

/// <summary>
/// Results from a single training iteration.
/// </summary>
public class TrainingIterationResults
{
    public int IterationNumber { get; set; }
    public int CollectedSamples { get; set; }
    public double DataCollectionTime { get; set; }
    public double TrainingTime { get; set; }
    public double EvaluationTime { get; set; }
    public GameSimulationResults EvaluationResults { get; set; }
    public List<double> ValidationLosses { get; } = new();

    public double TotalTime => DataCollectionTime + TrainingTime + EvaluationTime;

    public override string ToString()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Iteration {IterationNumber}:");
        sb.AppendLine($"  Samples Collected: {CollectedSamples}");
        sb.AppendLine($"  Time Breakdown:");
        sb.AppendLine($"    Data Collection: {DataCollectionTime:F2}s");
        sb.AppendLine($"    Training: {TrainingTime:F2}s");
        sb.AppendLine($"    Evaluation: {EvaluationTime:F2}s");
        sb.AppendLine($"    Total: {TotalTime:F2}s");
        
        if (EvaluationResults != null)
        {
            sb.AppendLine($"  Performance:");
            sb.AppendLine($"    Win Rate: {EvaluationResults.GetWinRate(0):P2}");
            sb.AppendLine($"    Average Ranking: {EvaluationResults.GetAverageRanking(0):F2}");
        }

        return sb.ToString();
    }
}

/// <summary>
/// Hyperparameter configuration for training.
/// </summary>
public class TrainingConfig
{
    public int MCTSGamesToCollect { get; set; } = 10;
    public int MCTSSimulationsPerMove { get; set; } = 100;
    public int TrainingEpochs { get; set; } = 5;
    public double LearningRate { get; set; } = 0.001;
    public int BatchSize { get; set; } = 32;
    public int EvaluationGames { get; set; } = 20;
    public int Iterations { get; set; } = 3;

    public override string ToString()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Training Configuration:");
        sb.AppendLine($"  MCTS Games: {MCTSGamesToCollect}");
        sb.AppendLine($"  MCTS Simulations: {MCTSSimulationsPerMove}");
        sb.AppendLine($"  Training Epochs: {TrainingEpochs}");
        sb.AppendLine($"  Learning Rate: {LearningRate}");
        sb.AppendLine($"  Batch Size: {BatchSize}");
        sb.AppendLine($"  Evaluation Games: {EvaluationGames}");
        sb.AppendLine($"  Total Iterations: {Iterations}");
        return sb.ToString();
    }
}
