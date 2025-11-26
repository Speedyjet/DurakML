namespace DurakML;

/// <summary>
/// Policy network for Durak game AI.
/// Wraps the neural network and provides game-specific interfaces.
/// </summary>
public class PolicyNetwork
{
    private NeuralNetwork _network;
    private int _outputSize;
    public string Name { get; set; }
    public int Generation { get; set; }
    public DateTime CreatedAt { get; set; }

    public PolicyNetwork(int[] hiddenLayers, string name = "PolicyNetwork", int seed = 0)
    {
        Name = name;
        Generation = 0;
        CreatedAt = DateTime.Now;
        
        // Create network: input -> hidden layers -> output
        _network = new NeuralNetwork(StateEncoder.InputSize, hiddenLayers, StateEncoder.InputSize, seed);
        _outputSize = StateEncoder.InputSize;
    }

    /// <summary>
    /// Evaluate game state and return action probabilities.
    /// </summary>
    public double[] EvaluateState(GameState state, int playerIndex)
    {
        var encoded = StateEncoder.EncodeState(state, playerIndex);
        return _network.Forward(encoded);
    }

    /// <summary>
    /// Get the best action according to the network.
    /// </summary>
    public Card? ChooseCard(GameState state, int playerIndex, List<Card> validCards, Random random, bool useGreedy = false)
    {
        if (validCards.Count == 0)
            return null;

        var output = EvaluateState(state, playerIndex);
        var playerHand = state.Players[playerIndex].Hand;

        if (useGreedy)
        {
            // Greedy: select highest probability valid card
            double maxProb = -1;
            int bestIdx = -1;

            for (int i = 0; i < playerHand.Count && i < output.Length; i++)
            {
                if (validCards.Contains(playerHand[i]) && output[i] > maxProb)
                {
                    maxProb = output[i];
                    bestIdx = i;
                }
            }

            if (bestIdx >= 0)
                return playerHand[bestIdx];
        }
        else
        {
            // Stochastic: sample from probability distribution
            var probabilities = new double[playerHand.Count];
            double total = 0;

            for (int i = 0; i < playerHand.Count && i < output.Length; i++)
            {
                if (validCards.Contains(playerHand[i]))
                {
                    probabilities[i] = Math.Max(0, output[i]);
                    total += probabilities[i];
                }
            }

            if (total > 0)
            {
                for (int i = 0; i < probabilities.Length; i++)
                    probabilities[i] /= total;

                // Sample from distribution
                double roll = random.NextDouble();
                double cumulative = 0;

                for (int i = 0; i < probabilities.Length; i++)
                {
                    cumulative += probabilities[i];
                    if (roll <= cumulative && validCards.Contains(playerHand[i]))
                        return playerHand[i];
                }
            }
        }

        // Fallback: random valid card
        return validCards[random.Next(validCards.Count)];
    }

    /// <summary>
    /// Train the network on a batch of game states.
    /// </summary>
    public void TrainBatch(double[][] states, double[][] targets, double learningRate, int epochs = 1)
    {
        for (int epoch = 0; epoch < epochs; epoch++)
        {
            for (int i = 0; i < states.Length; i++)
            {
                _network.Backward(states[i], targets[i], learningRate);
            }
        }
    }

    /// <summary>
    /// Train on a single sample.
    /// </summary>
    public void TrainSingle(double[] state, double[] target, double learningRate)
    {
        _network.Backward(state, target, learningRate);
    }

    /// <summary>
    /// Compute loss for a batch (for validation).
    /// </summary>
    public double ComputeBatchLoss(double[][] states, double[][] targets)
    {
        double totalLoss = 0;

        for (int i = 0; i < states.Length; i++)
        {
            var output = _network.Forward(states[i]);
            double loss = ComputeCrossEntropyLoss(output, targets[i]);
            totalLoss += loss;
        }

        return totalLoss / states.Length;
    }

    /// <summary>
    /// Save network to file.
    /// </summary>
    public void Save(string filename)
    {
        _network.Save(filename);
    }

    /// <summary>
    /// Load network from file.
    /// </summary>
    public static PolicyNetwork Load(string filename, string name = "Loaded")
    {
        var network = new PolicyNetwork(Array.Empty<int>(), name);
        network._network = NeuralNetwork.Load(filename);
        return network;
    }

    /// <summary>
    /// Create a copy of this network.
    /// </summary>
    public PolicyNetwork Clone(string newName = "")
    {
        var clone = new PolicyNetwork(Array.Empty<int>(), newName.Length > 0 ? newName : Name + "_Clone");
        clone._network = _network.Clone();
        clone.Generation = Generation;
        return clone;
    }

    /// <summary>
    /// Cross-entropy loss for classification.
    /// </summary>
    private double ComputeCrossEntropyLoss(double[] output, double[] target)
    {
        double loss = 0;
        const double epsilon = 1e-7;

        for (int i = 0; i < output.Length; i++)
        {
            if (target[i] > 0)
            {
                double clipped = Math.Max(epsilon, Math.Min(1 - epsilon, output[i]));
                loss -= target[i] * Math.Log(clipped);
            }
        }

        return loss;
    }

    /// <summary>
    /// Get network statistics.
    /// </summary>
    public string GetInfo()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Policy Network: {Name}");
        sb.AppendLine($"Generation: {Generation}");
        sb.AppendLine($"Created: {CreatedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Input Size: {StateEncoder.InputSize}");
        sb.AppendLine($"Output Size: {_outputSize}");
        return sb.ToString();
    }
}

/// <summary>
/// Manages multiple policy networks for ensemble or tournament evaluation.
/// </summary>
public class PolicyNetworkEnsemble
{
    private List<PolicyNetwork> _networks;
    public int Size => _networks.Count;

    public PolicyNetworkEnsemble()
    {
        _networks = new List<PolicyNetwork>();
    }

    public void AddNetwork(PolicyNetwork network)
    {
        _networks.Add(network);
    }

    public void RemoveNetwork(int index)
    {
        if (index >= 0 && index < _networks.Count)
            _networks.RemoveAt(index);
    }

    public PolicyNetwork GetNetwork(int index) => _networks[index];

    /// <summary>
    /// Ensemble voting: average probabilities from all networks.
    /// </summary>
    public double[] EvaluateEnsemble(GameState state, int playerIndex)
    {
        if (_networks.Count == 0)
            return new double[StateEncoder.InputSize];

        var result = new double[StateEncoder.InputSize];

        foreach (var network in _networks)
        {
            var output = network.EvaluateState(state, playerIndex);
            for (int i = 0; i < result.Length; i++)
            {
                result[i] += output[i];
            }
        }

        for (int i = 0; i < result.Length; i++)
        {
            result[i] /= _networks.Count;
        }

        return result;
    }

    /// <summary>
    /// Save all networks to directory.
    /// </summary>
    public void SaveEnsemble(string directory)
    {
        System.IO.Directory.CreateDirectory(directory);

        for (int i = 0; i < _networks.Count; i++)
        {
            string filename = System.IO.Path.Combine(directory, $"network_{i:D3}.bin");
            _networks[i].Save(filename);
        }

        // Save metadata
        string metaFile = System.IO.Path.Combine(directory, "ensemble.txt");
        using var writer = new System.IO.StreamWriter(metaFile);
        writer.WriteLine($"Networks: {_networks.Count}");
        for (int i = 0; i < _networks.Count; i++)
        {
            writer.WriteLine($"  {i}: {_networks[i].Name} (Gen {_networks[i].Generation})");
        }
    }

    /// <summary>
    /// Load ensemble from directory.
    /// </summary>
    public static PolicyNetworkEnsemble LoadEnsemble(string directory)
    {
        var ensemble = new PolicyNetworkEnsemble();

        var files = System.IO.Directory.GetFiles(directory, "network_*.bin")
            .OrderBy(f => f)
            .ToList();

        foreach (var file in files)
        {
            var network = PolicyNetwork.Load(file, System.IO.Path.GetFileNameWithoutExtension(file));
            ensemble.AddNetwork(network);
        }

        return ensemble;
    }
}
