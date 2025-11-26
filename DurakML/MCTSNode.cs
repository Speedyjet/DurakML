namespace DurakML;

/// <summary>
/// Represents a node in the Monte Carlo Tree Search tree.
/// Each node corresponds to a game state and tracks visit statistics.
/// </summary>
public class MCTSNode
{
    public GameState State { get; }
    public MCTSNode? Parent { get; set; }
    public Dictionary<GameAction, MCTSNode> Children { get; }
    
    // Statistics for UCB1 calculation
    public int VisitCount { get; set; }
    public double[] WinCounts { get; } // Wins per player
    public double[] ScoreCounts { get; } // Score accumulation per player
    
    public GameAction? ActionFromParent { get; set; }
    public int NumberOfPlayers { get; }
    public const double DefaultExplorationConstant = 1.414213562; // sqrt(2)

    public MCTSNode(GameState state, int numberOfPlayers)
    {
        State = state;
        Children = new Dictionary<GameAction, MCTSNode>();
        VisitCount = 0;
        WinCounts = new double[numberOfPlayers];
        ScoreCounts = new double[numberOfPlayers];
        NumberOfPlayers = numberOfPlayers;
    }

    /// <summary>
    /// Calculate UCB1 value for this node given a parent's visit count and exploration constant.
    /// Used to balance exploitation vs exploration in tree traversal.
    /// </summary>
    public double GetUCB1Value(int parentVisits, double explorationConstant = -1)
    {
        if (explorationConstant < 0)
            explorationConstant = DefaultExplorationConstant;

        if (VisitCount == 0)
            return double.MaxValue; // Unvisited nodes have highest priority

        // Average win rate for current player
        int currentPlayerIndex = State.AttackerIndex;
        double exploitation = WinCounts[currentPlayerIndex] / VisitCount;
        
        // Exploration bonus
        double exploration = explorationConstant * Math.Sqrt(Math.Log(parentVisits) / VisitCount);

        return exploitation + exploration;
    }

    /// <summary>
    /// Get the best child node based on UCB1 for tree traversal.
    /// </summary>
    public (MCTSNode? node, GameAction? action) GetBestChild(double explorationConstant = -1)
    {
        if (explorationConstant < 0)
            explorationConstant = DefaultExplorationConstant;

        if (Children.Count == 0)
            return (null, null);

        var bestChild = Children
            .MaxBy(kvp => kvp.Value.GetUCB1Value(VisitCount, explorationConstant));

        return (bestChild.Value, bestChild.Key);
    }

    /// <summary>
    /// Check if this node has been fully explored (all children have at least 1 visit).
    /// </summary>
    public bool IsFullyExplored(List<GameAction> possibleActions)
    {
        return possibleActions.All(action => Children.ContainsKey(action) && Children[action].VisitCount > 0);
    }

    /// <summary>
    /// Get an unvisited child action.
    /// </summary>
    public GameAction? GetUnvisitedAction(List<GameAction> possibleActions)
    {
        foreach (var action in possibleActions)
        {
            if (!Children.ContainsKey(action) || Children[action].VisitCount == 0)
                return action;
        }
        return null;
    }

    /// <summary>
    /// Backpropagate results from a playout to update statistics.
    /// Rankings: lower is better (1 = winner, last = fool).
    /// </summary>
    public void Backpropagate(int[] finalRankings)
    {
        VisitCount++;

        // Convert rankings to scores (higher is better)
        for (int i = 0; i < NumberOfPlayers; i++)
        {
            if (finalRankings[i] > 0)
            {
                // Score is inverse of ranking: ranking 1 -> score 4, ranking 2 -> score 3, etc.
                double score = NumberOfPlayers - finalRankings[i] + 1;
                ScoreCounts[i] += score;

                // Win if ranked 1st
                if (finalRankings[i] == 1)
                    WinCounts[i]++;
            }
        }

        // Propagate up the tree
        Parent?.Backpropagate(finalRankings);
    }

    /// <summary>
    /// Get average score for a player.
    /// </summary>
    public double GetAverageScore(int playerIndex)
    {
        return VisitCount > 0 ? ScoreCounts[playerIndex] / VisitCount : 0;
    }

    /// <summary>
    /// Get win rate for a player.
    /// </summary>
    public double GetWinRate(int playerIndex)
    {
        return VisitCount > 0 ? WinCounts[playerIndex] / VisitCount : 0;
    }

    /// <summary>
    /// Get the best action to play from this node based on visit counts.
    /// Uses exploitation strategy: choose most visited child.
    /// </summary>
    public GameAction? GetBestAction()
    {
        if (Children.Count == 0)
            return null;

        // Select most visited child
        var bestAction = Children
            .MaxBy(kvp => kvp.Value.VisitCount)
            .Key;

        return bestAction;
    }

    /// <summary>
    /// Create child node for an action if it doesn't exist.
    /// </summary>
    public MCTSNode GetOrCreateChild(GameAction action, GameState newState)
    {
        if (!Children.ContainsKey(action))
        {
            var child = new MCTSNode(newState, NumberOfPlayers)
            {
                Parent = this,
                ActionFromParent = action
            };
            Children[action] = child;
        }

        return Children[action];
    }

    /// <summary>
    /// Get statistics summary for debugging.
    /// </summary>
    public string GetStatistics()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Visits: {VisitCount}");
        for (int i = 0; i < NumberOfPlayers; i++)
        {
            sb.AppendLine($"  Player {i}: Wins={WinCounts[i]:F1}, Avg Score={GetAverageScore(i):F2}, Win Rate={GetWinRate(i):P2}");
        }
        return sb.ToString();
    }
}
