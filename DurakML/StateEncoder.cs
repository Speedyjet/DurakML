namespace DurakML;

/// <summary>
/// Encodes game state into neural network input vectors.
/// Converts complex game state into normalized numerical features.
/// </summary>
public class StateEncoder
{
    public const int InputSize = 100; // Total features for neural network input

    /// <summary>
    /// Encode a game state into a feature vector for the neural network.
    /// </summary>
    public static double[] EncodeState(GameState state, int playerIndex)
    {
        var features = new double[InputSize];
        int idx = 0;

        // Player hand information (12 features)
        // Own hand size
        features[idx++] = NormalizeValue(state.Players[playerIndex].Hand.Count, 0, 6, true);

        // Attacker hand size
        features[idx++] = NormalizeValue(state.Attacker.Hand.Count, 0, 6, true);

        // Defender hand size
        features[idx++] = NormalizeValue(state.Defender.Hand.Count, 0, 6, true);

        // Other players' hand sizes (up to 3 other players)
        for (int i = 0; i < 3; i++)
        {
            if (playerIndex + i + 1 < state.NumberOfPlayers)
            {
                int otherIdx = (playerIndex + i + 1) % state.NumberOfPlayers;
                features[idx++] = NormalizeValue(state.Players[otherIdx].Hand.Count, 0, 6, true);
            }
            else
            {
                features[idx++] = 0;
            }
        }

        // Card rank distribution in own hand (13 features for ranks 2-A)
        var rankDistribution = new int[13];
        foreach (var card in state.Players[playerIndex].Hand)
        {
            rankDistribution[(int)card.Rank - 2]++;
        }
        for (int i = 0; i < 13; i++)
        {
            features[idx++] = NormalizeValue(rankDistribution[i], 0, 2, true);
        }

        // Table state (15 features)
        features[idx++] = NormalizeValue(state.TableCards.Count, 0, 6, true);
        
        // Number of beaten vs unbeaten cards
        int beatenCount = state.TableCards.Count(tc => tc.Defense.HasValue);
        int unbeatenCount = state.TableCards.Count - beatenCount;
        features[idx++] = NormalizeValue(beatenCount, 0, 6, true);
        features[idx++] = NormalizeValue(unbeatenCount, 0, 6, true);

        // Ranks currently in play
        var ranksInPlay = state.GetRanksInPlay();
        var rankInPlayMask = new int[13];
        foreach (var rank in ranksInPlay)
        {
            rankInPlayMask[(int)rank - 2]++;
        }
        for (int i = 0; i < 13; i++)
        {
            features[idx++] = rankInPlayMask[i] > 0 ? 1.0 : 0.0;
        }

        // Game state information (10 features)
        features[idx++] = (double)state.CurrentPhase / 4.0; // Normalize phase (0-3)
        features[idx++] = NormalizeValue(state.RoundNumber, 0, 20, true);
        features[idx++] = NormalizeValue(state.Deck.RemainingCards, 0, 52, true);
        
        // Position information (is player attacker, defender, etc.)
        features[idx++] = state.AttackerIndex == playerIndex ? 1.0 : 0.0;
        features[idx++] = state.DefenderIndex == playerIndex ? 1.0 : 0.0;
        features[idx++] = (double)state.GetActivePlayerIndices().Count / state.NumberOfPlayers;

        // Trump suit information (4 features - one-hot)
        for (int suit = 0; suit < 4; suit++)
        {
            features[idx++] = (int)state.Deck.TrumpSuit == suit ? 1.0 : 0.0;
        }

        // Player elimination status (max 6 players)
        for (int i = 0; i < Math.Min(6, state.NumberOfPlayers); i++)
        {
            features[idx++] = state.Players[i].IsEliminated ? 0.0 : 1.0;
        }

        // Hand card suit distribution (4 features)
        var suitDistribution = new int[4];
        foreach (var card in state.Players[playerIndex].Hand)
        {
            suitDistribution[(int)card.Suit]++;
        }
        for (int i = 0; i < 4; i++)
        {
            features[idx++] = NormalizeValue(suitDistribution[i], 0, 6, true);
        }

        // Pad remaining features with zeros if needed
        while (idx < InputSize)
        {
            features[idx++] = 0.0;
        }

        return features;
    }

    /// <summary>
    /// Encode valid actions for decision making.
    /// Creates output vector where each index represents a card in hand.
    /// </summary>
    public static double[] EncodeActions(List<Card> validCards, GameState state, int playerIndex)
    {
        var playerHand = state.Players[playerIndex].Hand;
        var output = new double[playerHand.Count + 1]; // +1 for pass action

        for (int i = 0; i < playerHand.Count; i++)
        {
            output[i] = validCards.Contains(playerHand[i]) ? 1.0 : 0.0;
        }

        // Last element: pass action (always valid)
        output[^1] = 1.0;

        // Normalize to probability distribution
        double sum = output.Sum();
        for (int i = 0; i < output.Length; i++)
        {
            output[i] /= sum;
        }

        return output;
    }

    /// <summary>
    /// Create target distribution from MCTS visit counts.
    /// This is what the network will try to match.
    /// </summary>
    public static double[] CreateTargetFromMCTS(List<GameAction> mctsActions, 
        MCTSNode rootNode, List<Card> playerHand, double temperature = 1.0)
    {
        var target = new double[playerHand.Count + 1];

        // Accumulate visit counts for each action
        foreach (var action in mctsActions)
        {
            if (rootNode.Children.TryGetValue(action, out var child))
            {
                double visitProbability = Math.Pow(child.VisitCount, 1.0 / temperature);

                if (action is AttackAction attackAction)
                {
                    int cardIdx = playerHand.IndexOf(attackAction.Card);
                    if (cardIdx >= 0)
                        target[cardIdx] += visitProbability;
                }
                else if (action is DefenseAction defenseAction)
                {
                    int cardIdx = playerHand.IndexOf(defenseAction.DefenseCard);
                    if (cardIdx >= 0)
                        target[cardIdx] += visitProbability;
                }
                else if (action is PassAction)
                {
                    target[^1] += visitProbability;
                }
            }
        }

        // Normalize to probability distribution
        double sum = target.Sum();
        if (sum > 0)
        {
            for (int i = 0; i < target.Length; i++)
            {
                target[i] /= sum;
            }
        }
        else
        {
            // Fallback: uniform distribution
            for (int i = 0; i < target.Length; i++)
                target[i] = 1.0 / target.Length;
        }

        return target;
    }

    /// <summary>
    /// Normalize a value to [0, 1] range.
    /// </summary>
    private static double NormalizeValue(double value, double min, double max, bool clamp = true)
    {
        if (max <= min)
            return 0.5;

        double normalized = (value - min) / (max - min);
        
        if (clamp)
            normalized = Math.Max(0, Math.Min(1, normalized));

        return normalized;
    }

    /// <summary>
    /// Decode network output to action probabilities.
    /// </summary>
    public static Dictionary<int, double> DecodeOutput(double[] output, List<Card> validCards)
    {
        var actionProbs = new Dictionary<int, double>();

        // Map output indices to card indices
        for (int i = 0; i < validCards.Count; i++)
        {
            if (i < output.Length)
                actionProbs[i] = output[i];
        }

        // Pass action is last output
        if (output.Length > 0)
            actionProbs[-1] = output[^1];

        return actionProbs;
    }

    /// <summary>
    /// Select action based on network output probabilities.
    /// </summary>
    public static int SelectActionFromOutput(double[] output, List<Card> validCardIndices, Random random)
    {
        // Ensure output is valid probability distribution
        if (output.Length == 0)
            return -1; // Pass

        // Create cumulative distribution
        var cumulative = new double[output.Length];
        cumulative[0] = output[0];
        for (int i = 1; i < output.Length; i++)
        {
            cumulative[i] = cumulative[i - 1] + output[i];
        }

        // Sample from distribution
        double roll = random.NextDouble() * cumulative[^1];
        for (int i = 0; i < cumulative.Length; i++)
        {
            if (roll <= cumulative[i])
                return i < validCardIndices.Count ? i : -1; // -1 for pass
        }

        return -1; // Default to pass
    }
}

/// <summary>
/// Batch encoding for training efficiency.
/// </summary>
public class BatchEncoder
{
    public double[][] States { get; set; }
    public double[][] Targets { get; set; }

    public BatchEncoder(int batchSize, int inputSize, int outputSize)
    {
        States = new double[batchSize][];
        Targets = new double[batchSize][];

        for (int i = 0; i < batchSize; i++)
        {
            States[i] = new double[inputSize];
            Targets[i] = new double[outputSize];
        }
    }

    public void AddSample(int index, double[] state, double[] target)
    {
        if (index < States.Length)
        {
            System.Buffer.BlockCopy(state, 0, States[index], 0, state.Length * sizeof(double));
            System.Buffer.BlockCopy(target, 0, Targets[index], 0, target.Length * sizeof(double));
        }
    }
}
