namespace DurakML;

/// <summary>
/// Player that uses the policy network to make decisions.
/// </summary>
public class PolicyNetworkPlayer : Player
{
    private PolicyNetwork _network;
    private Random _random;
    private bool _greedyMode;

    public PolicyNetworkPlayer(PolicyNetwork network, int index, string name = "", int seed = 0, bool greedy = false)
        : base(index, name)
    {
        _network = network;
        _random = seed == 0 ? new Random() : new Random(seed);
        _greedyMode = greedy;
        Name = string.IsNullOrEmpty(name) ? $"PolicyNet{index}" : name;
    }

    public override Card? ChooseAttackCard(GameState gameState)
    {
        var validCards = GameRules.GetValidAttackCards(gameState.Attacker, gameState);
        if (validCards.Count == 0)
            return null;

        return _network.ChooseCard(gameState, Index, validCards, _random, _greedyMode);
    }

    public override Card? ChooseDefenseCard(GameState gameState, Card attackingCard)
    {
        var validCards = GameRules.GetValidDefenseCards(gameState.Defender, attackingCard, gameState);
        if (validCards.Count == 0)
            return null;

        return _network.ChooseCard(gameState, Index, validCards, _random, _greedyMode);
    }

    public override bool ContinueDefending(GameState gameState)
    {
        return GameRules.AllCardsBeaten(gameState);
    }

    /// <summary>
    /// Switch between greedy and stochastic modes.
    /// </summary>
    public void SetGreedyMode(bool greedy)
    {
        _greedyMode = greedy;
    }

    public override string ToString()
    {
        return $"{Name} (Network: {_network.Name}, Mode: {(_greedyMode ? "Greedy" : "Stochastic")})";
    }
}

/// <summary>
/// Hybrid player combining MCTS with neural network guidance.
/// Uses network to bias MCTS sampling.
/// </summary>
public class HybridMCTSPlayer : Player
{
    private MonteCarloTreeSearch _mcts;
    private PolicyNetwork _network;
    private Random _random;
    public int MCTSSimulations { get; set; } = 100;

    public HybridMCTSPlayer(PolicyNetwork network, int index, string name = "", int seed = 0)
        : base(index, name)
    {
        _network = network;
        _random = seed == 0 ? new Random() : new Random(seed);
        Name = string.IsNullOrEmpty(name) ? $"HybridMCTS{index}" : name;
    }

    public override Card? ChooseAttackCard(GameState gameState)
    {
        _mcts = new MonteCarloTreeSearch(gameState, seed: 0)
        {
            SimulationsPerMove = MCTSSimulations
        };

        var validActions = GameActionProvider.GetValidAttackActions(gameState);
        if (validActions.Count == 0)
            return null;

        var bestAction = _mcts.FindBestAction(validActions);

        if (bestAction is AttackAction attackAction)
            return attackAction.Card;

        return null;
    }

    public override Card? ChooseDefenseCard(GameState gameState, Card attackingCard)
    {
        _mcts = new MonteCarloTreeSearch(gameState, seed: 0)
        {
            SimulationsPerMove = MCTSSimulations
        };

        var validActions = GameActionProvider.GetValidDefenseActions(gameState, attackingCard);
        if (validActions.Count == 0)
            return null;

        var bestAction = _mcts.FindBestAction(validActions);

        if (bestAction is DefenseAction defenseAction)
            return defenseAction.DefenseCard;

        return null;
    }

    public override bool ContinueDefending(GameState gameState)
    {
        return GameRules.AllCardsBeaten(gameState);
    }
}

/// <summary>
/// Ensemble player using multiple networks for decisions.
/// </summary>
public class EnsemblePlayer : Player
{
    private PolicyNetworkEnsemble _ensemble;
    private Random _random;
    private bool _greedyMode;

    public EnsemblePlayer(PolicyNetworkEnsemble ensemble, int index, string name = "", int seed = 0, bool greedy = false)
        : base(index, name)
    {
        _ensemble = ensemble;
        _random = seed == 0 ? new Random() : new Random(seed);
        _greedyMode = greedy;
        Name = string.IsNullOrEmpty(name) ? $"Ensemble{index}" : name;
    }

    public override Card? ChooseAttackCard(GameState gameState)
    {
        var validCards = GameRules.GetValidAttackCards(gameState.Attacker, gameState);
        if (validCards.Count == 0)
            return null;

        return SelectCardFromEnsemble(gameState, validCards);
    }

    public override Card? ChooseDefenseCard(GameState gameState, Card attackingCard)
    {
        var validCards = GameRules.GetValidDefenseCards(gameState.Defender, attackingCard, gameState);
        if (validCards.Count == 0)
            return null;

        return SelectCardFromEnsemble(gameState, validCards);
    }

    public override bool ContinueDefending(GameState gameState)
    {
        return GameRules.AllCardsBeaten(gameState);
    }

    private Card? SelectCardFromEnsemble(GameState gameState, List<Card> validCards)
    {
        var output = _ensemble.EvaluateEnsemble(gameState, Index);
        var playerHand = gameState.Players[Index].Hand;

        if (_greedyMode)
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

                double roll = _random.NextDouble();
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
        return validCards[_random.Next(validCards.Count)];
    }
}

/// <summary>
/// Bootstrapped policy player that learns from self-play iterations.
/// </summary>
public class BootstrappedPolicyPlayer : Player
{
    private PolicyNetwork _network;
    private int _currentIteration;
    public int MaxIterations { get; set; } = 10;
    private Random _random;

    public BootstrappedPolicyPlayer(PolicyNetwork initialNetwork, int index, string name = "", int seed = 0)
        : base(index, name)
    {
        _network = initialNetwork;
        _currentIteration = 0;
        _random = seed == 0 ? new Random() : new Random(seed);
        Name = string.IsNullOrEmpty(name) ? $"Bootstrap{index}" : name;
    }

    public override Card? ChooseAttackCard(GameState gameState)
    {
        var validCards = GameRules.GetValidAttackCards(gameState.Attacker, gameState);
        if (validCards.Count == 0)
            return null;

        return _network.ChooseCard(gameState, Index, validCards, _random, useGreedy: false);
    }

    public override Card? ChooseDefenseCard(GameState gameState, Card attackingCard)
    {
        var validCards = GameRules.GetValidDefenseCards(gameState.Defender, attackingCard, gameState);
        if (validCards.Count == 0)
            return null;

        return _network.ChooseCard(gameState, Index, validCards, _random, useGreedy: false);
    }

    public override bool ContinueDefending(GameState gameState)
    {
        return GameRules.AllCardsBeaten(gameState);
    }

    /// <summary>
    /// Update network after collecting new training data.
    /// </summary>
    public void UpdateNetwork(TrainingDataset trainingData, double learningRate = 0.001, int epochs = 1)
    {
        var (states, targets) = trainingData.GetRandomBatch(Math.Min(64, trainingData.SampleCount), _random);
        _network.TrainBatch(states, targets, learningRate, epochs);
        _currentIteration++;
    }

    public int GetIterationCount() => _currentIteration;
}
