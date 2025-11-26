namespace DurakML;

/// <summary>
/// Represents a single training sample: game state and target distribution from MCTS.
/// </summary>
public class TrainingSample
{
    public double[] State { get; set; }           // Encoded game state
    public double[] Target { get; set; }          // Target action probabilities from MCTS
    public int PlayerIndex { get; set; }
    public int RoundNumber { get; set; }
    public DateTime CreatedAt { get; set; }

    public TrainingSample(double[] state, double[] target, int playerIndex = 0)
    {
        State = state;
        Target = target;
        PlayerIndex = playerIndex;
        CreatedAt = DateTime.Now;
    }
}

/// <summary>
/// Manages a dataset of training samples.
/// </summary>
public class TrainingDataset
{
    private List<TrainingSample> _samples;
    public string Name { get; set; }
    public int SampleCount => _samples.Count;

    public TrainingDataset(string name = "Dataset")
    {
        Name = name;
        _samples = new List<TrainingSample>();
    }

    public void AddSample(TrainingSample sample)
    {
        _samples.Add(sample);
    }

    public void AddSamples(IEnumerable<TrainingSample> samples)
    {
        _samples.AddRange(samples);
    }

    public TrainingSample GetSample(int index) => _samples[index];

    public List<TrainingSample> GetAllSamples() => new List<TrainingSample>(_samples);

    /// <summary>
    /// Get a random batch of samples for training.
    /// </summary>
    public (double[][] states, double[][] targets) GetRandomBatch(int batchSize, Random random)
    {
        if (batchSize > _samples.Count)
            batchSize = _samples.Count;

        var indices = Enumerable.Range(0, _samples.Count)
            .OrderBy(_ => random.Next())
            .Take(batchSize)
            .ToList();

        var states = new double[batchSize][];
        var targets = new double[batchSize][];

        for (int i = 0; i < batchSize; i++)
        {
            var sample = _samples[indices[i]];
            states[i] = (double[])sample.State.Clone();
            targets[i] = (double[])sample.Target.Clone();
        }

        return (states, targets);
    }

    /// <summary>
    /// Get samples sequentially for validation.
    /// </summary>
    public (double[][] states, double[][] targets) GetSequentialBatch(int batchSize, int startIdx = 0)
    {
        int actualSize = Math.Min(batchSize, _samples.Count - startIdx);
        
        var states = new double[actualSize][];
        var targets = new double[actualSize][];

        for (int i = 0; i < actualSize; i++)
        {
            var sample = _samples[startIdx + i];
            states[i] = (double[])sample.State.Clone();
            targets[i] = (double[])sample.Target.Clone();
        }

        return (states, targets);
    }

    /// <summary>
    /// Clear all samples.
    /// </summary>
    public void Clear()
    {
        _samples.Clear();
    }

    /// <summary>
    /// Split dataset into train/validation sets.
    /// </summary>
    public (TrainingDataset train, TrainingDataset validation) Split(double trainRatio = 0.8, Random? random = null)
    {
        random ??= new Random();
        var shuffled = _samples.OrderBy(_ => random.Next()).ToList();

        int trainSize = (int)(_samples.Count * trainRatio);

        var trainDataset = new TrainingDataset($"{Name}_Train");
        var valDataset = new TrainingDataset($"{Name}_Val");

        for (int i = 0; i < trainSize; i++)
            trainDataset.AddSample(shuffled[i]);

        for (int i = trainSize; i < shuffled.Count; i++)
            valDataset.AddSample(shuffled[i]);

        return (trainDataset, valDataset);
    }

    /// <summary>
    /// Save dataset to file.
    /// </summary>
    public void Save(string filename)
    {
        using var writer = new System.IO.BinaryWriter(System.IO.File.Create(filename));
        writer.Write(_samples.Count);
        writer.Write(StateEncoder.InputSize);

        foreach (var sample in _samples)
        {
            writer.Write(sample.PlayerIndex);
            writer.Write(sample.RoundNumber);

            // Write state
            for (int i = 0; i < sample.State.Length; i++)
                writer.Write(sample.State[i]);

            // Write target
            for (int i = 0; i < sample.Target.Length; i++)
                writer.Write(sample.Target[i]);
        }
    }

    /// <summary>
    /// Load dataset from file.
    /// </summary>
    public static TrainingDataset Load(string filename, string name = "Loaded")
    {
        var dataset = new TrainingDataset(name);

        using var reader = new System.IO.BinaryReader(System.IO.File.OpenRead(filename));
        int sampleCount = reader.ReadInt32();
        int inputSize = reader.ReadInt32();

        for (int i = 0; i < sampleCount; i++)
        {
            int playerIndex = reader.ReadInt32();
            int roundNumber = reader.ReadInt32();

            var state = new double[inputSize];
            for (int j = 0; j < inputSize; j++)
                state[j] = reader.ReadDouble();

            var target = new double[inputSize];
            for (int j = 0; j < inputSize; j++)
                target[j] = reader.ReadDouble();

            var sample = new TrainingSample(state, target, playerIndex) { RoundNumber = roundNumber };
            dataset.AddSample(sample);
        }

        return dataset;
    }

    /// <summary>
    /// Export dataset to CSV for analysis.
    /// </summary>
    public void ExportToCSV(string filename)
    {
        using var writer = new System.IO.StreamWriter(filename);
        
        // Header
        writer.Write("PlayerIndex,RoundNumber,CreatedAt");
        for (int i = 0; i < StateEncoder.InputSize; i++)
            writer.Write($",State_{i}");
        for (int i = 0; i < StateEncoder.InputSize; i++)
            writer.Write($",Target_{i}");
        writer.WriteLine();

        // Data
        foreach (var sample in _samples)
        {
            writer.Write($"{sample.PlayerIndex},{sample.RoundNumber},{sample.CreatedAt:yyyy-MM-dd HH:mm:ss}");
            
            foreach (var val in sample.State)
                writer.Write($",{val:F6}");

            foreach (var val in sample.Target)
                writer.Write($",{val:F6}");

            writer.WriteLine();
        }
    }

    public override string ToString()
    {
        return $"TrainingDataset: {Name} ({SampleCount} samples)";
    }
}

/// <summary>
/// Collects training data by running games with MCTS and recording samples.
/// </summary>
public class DataCollector
{
    private TrainingDataset _dataset;
    private Random _random;

    public DataCollector(int seed = 0)
    {
        _dataset = new TrainingDataset("CollectedData");
        _random = seed == 0 ? new Random() : new Random(seed);
    }

    /// <summary>
    /// Run a game and collect training data from both players' perspectives.
    /// </summary>
    public void CollectFromGame(List<Player> players, int mctsSimulations = 100, int gameId = 0)
    {
        var game = new DurakGame(players, seed: gameId);
        game.Initialize();

        var mcts = new MonteCarloTreeSearch(game.State, seed: gameId);
        mcts.SimulationsPerMove = mctsSimulations;

        while (!game.IsGameOver && game.State.RoundNumber < 50) // Limit rounds
        {
            var currentState = game.State;
            var playerIndex = currentState.AttackerIndex; // or DefenderIndex

            // Run MCTS to get reference policy
            var validActions = GetValidActions(currentState);
            if (validActions.Count > 0)
            {
                var bestAction = mcts.FindBestAction(validActions);

                // Collect sample
                var encoded = StateEncoder.EncodeState(currentState, playerIndex);
                var target = StateEncoder.CreateTargetFromMCTS(
                    validActions, 
                    mcts.Root, 
                    currentState.Players[playerIndex].Hand,
                    temperature: 1.0
                );

                _dataset.AddSample(new TrainingSample(encoded, target, playerIndex)
                {
                    RoundNumber = currentState.RoundNumber
                });
            }

            game.PlayRound();
        }
    }

    /// <summary>
    /// Collect data from multiple self-play games.
    /// </summary>
    public void CollectFromMultipleGames(int numberOfGames, int mctsSimulations = 100)
    {
        for (int g = 0; g < numberOfGames; g++)
        {
            var players = new List<Player>
            {
                new PassivePlayer(0, "P0", seed: g),
                new PassivePlayer(1, "P1", seed: g + 1000),
                new PassivePlayer(2, "P2", seed: g + 2000)
            };

            CollectFromGame(players, mctsSimulations, g);

            if ((g + 1) % 10 == 0)
                Console.WriteLine($"Collected data from {g + 1} games ({_dataset.SampleCount} samples)");
        }
    }

    private List<GameAction> GetValidActions(GameState state)
    {
        if (state.CurrentPhase == GamePhase.Attack)
        {
            return GameActionProvider.GetValidAttackActions(state);
        }
        else if (state.CurrentPhase == GamePhase.Defense)
        {
            var unbeatenIdx = state.TableCards.FindIndex(tc => tc.Defense == null);
            if (unbeatenIdx >= 0)
            {
                return GameActionProvider.GetValidDefenseActions(state, state.TableCards[unbeatenIdx].Attack);
            }
        }

        return new List<GameAction>();
    }

    public TrainingDataset GetDataset() => _dataset;
}
