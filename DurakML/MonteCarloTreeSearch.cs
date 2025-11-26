namespace DurakML;

/// <summary>
/// Monte Carlo Tree Search implementation for Durak game.
/// Uses UCB1 for node selection and random playout for evaluation.
/// </summary>
public class MonteCarloTreeSearch
{
    private MCTSNode _root;
    public MCTSNode Root => _root; // Expose root for external access
    private Random _random;
    private int _totalSimulations;
    private Dictionary<int, int> _simulationOutcomes; // Player index -> wins

    public int SimulationsPerMove { get; set; } = 1000;
    public double ExplorationConstant { get; set; } = Math.Sqrt(2);
    public int MaxDepth { get; set; } = 50;

    public MonteCarloTreeSearch(GameState initialState, int seed = 0)
    {
        _root = new MCTSNode(initialState, initialState.NumberOfPlayers);
        _random = seed == 0 ? new Random() : new Random(seed);
        _totalSimulations = 0;
        _simulationOutcomes = new Dictionary<int, int>();
        for (int i = 0; i < initialState.NumberOfPlayers; i++)
            _simulationOutcomes[i] = 0;
    }

    /// <summary>
    /// Run MCTS for the specified number of simulations and return the best action.
    /// </summary>
    public GameAction? FindBestAction(List<GameAction> possibleActions)
    {
        for (int i = 0; i < SimulationsPerMove; i++)
        {
            MCTSNode? selectedNode = Selection(_root);
            if (selectedNode == null) continue;

            MCTSNode? expandedNode = Expansion(selectedNode, possibleActions);
            if (expandedNode == null) continue;

            int[] playoutResult = Playout(expandedNode.State);

            Backpropagation(expandedNode, playoutResult);
            _totalSimulations++;
        }

        return _root.GetBestAction();
    }

    /// <summary>
    /// SELECTION phase: traverse tree using UCB1 until we reach a node with unvisited children.
    /// </summary>
    private MCTSNode? Selection(MCTSNode node)
    {
        while (!node.State.IsGameOver)
        {
            // Get possible actions for current state
            var possibleActions = GetPossibleActions(node.State);
            if (possibleActions.Count == 0)
                return null;

            // Check if node is fully explored
            if (!node.IsFullyExplored(possibleActions))
            {
                return node; // Node has unvisited children, ready for expansion
            }

            // All children explored, select best child via UCB1
            var (bestChild, _) = node.GetBestChild(ExplorationConstant);
            if (bestChild == null)
                return null;

            node = bestChild;
        }

        return node;
    }

    /// <summary>
    /// EXPANSION phase: create and select a new child node.
    /// </summary>
    private MCTSNode? Expansion(MCTSNode node, List<GameAction> possibleActions)
    {
        var unvisitedAction = node.GetUnvisitedAction(possibleActions);
        if (unvisitedAction == null)
            return null;

        // Apply action to create new state
        var newState = ApplyActionToState(node.State, unvisitedAction);
        if (newState == null)
            return null;

        // Create and add child node
        var child = node.GetOrCreateChild(unvisitedAction, newState);
        return child;
    }

    /// <summary>
    /// PLAYOUT phase: simulate rest of game with random moves.
    /// </summary>
    private int[] Playout(GameState state)
    {
        var playoutState = CopyGameState(state);
        int depth = 0;

        while (!playoutState.IsGameOver && depth < MaxDepth)
        {
            var possibleActions = GetPossibleActions(playoutState);
            if (possibleActions.Count == 0)
                break;

            // Random move selection
            var randomAction = possibleActions[_random.Next(possibleActions.Count)];
            var nextState = ApplyActionToState(playoutState, randomAction);
            
            if (nextState == null)
                break;

            playoutState = nextState;
            depth++;
        }

        // Extract final rankings
        var rankings = new int[playoutState.NumberOfPlayers];
        for (int i = 0; i < playoutState.NumberOfPlayers; i++)
        {
            rankings[i] = playoutState.Players[i].IsEliminated 
                ? playoutState.NumberOfPlayers - playoutState.GetActivePlayerIndices().Count + 1
                : playoutState.NumberOfPlayers;
        }

        // Winner gets ranking 1
        var activeIndices = playoutState.GetActivePlayerIndices();
        if (activeIndices.Count == 1)
            rankings[activeIndices[0]] = 1;

        return rankings;
    }

    /// <summary>
    /// BACKPROPAGATION phase: update statistics for all nodes in the path.
    /// </summary>
    private void Backpropagation(MCTSNode node, int[] playoutResult)
    {
        node.Backpropagate(playoutResult);
        
        // Track outcomes at root
        for (int i = 0; i < playoutResult.Length; i++)
        {
            if (playoutResult[i] == 1) // Winner
                _simulationOutcomes[i]++;
        }
    }

    /// <summary>
    /// Get all possible actions for the current game state.
    /// This is a simplified version - in real game it's more complex.
    /// </summary>
    private List<GameAction> GetPossibleActions(GameState state)
    {
        // For MCTS, we need to determine whose turn it is
        // In Durak, the phase determines valid actions
        
        if (state.CurrentPhase == GamePhase.Attack)
        {
            return GameActionProvider.GetValidAttackActions(state);
        }
        else if (state.CurrentPhase == GamePhase.Defense)
        {
            // Find unbeaten card
            var unbeatenIndex = state.TableCards.FindIndex(tc => tc.Defense == null);
            if (unbeatenIndex >= 0)
            {
                var attackCard = state.TableCards[unbeatenIndex].Attack;
                return GameActionProvider.GetValidDefenseActions(state, attackCard);
            }
        }

        return new List<GameAction>();
    }

    /// <summary>
    /// Apply an action to a game state and return the new state.
    /// </summary>
    private GameState? ApplyActionToState(GameState state, GameAction action)
    {
        try
        {
            var newState = CopyGameState(state);

            if (action is AttackAction attackAction)
            {
                if (!newState.Attacker.HasCard(attackAction.Card))
                    return null;

                newState.Attacker.RemoveCard(attackAction.Card);
                newState.TableCards.Add((attackAction.Card, null));
            }
            else if (action is DefenseAction defenseAction)
            {
                if (!newState.Defender.HasCard(defenseAction.DefenseCard))
                    return null;

                newState.Defender.RemoveCard(defenseAction.DefenseCard);
                var unbeatenIndex = newState.TableCards.FindIndex(tc => tc.Defense == null);
                if (unbeatenIndex >= 0)
                {
                    var (attack, _) = newState.TableCards[unbeatenIndex];
                    newState.TableCards[unbeatenIndex] = (attack, defenseAction.DefenseCard);
                }
            }
            else if (action is PassAction passAction)
            {
                if (passAction.ActionType == PassActionType.AttackerPass)
                {
                    // Attacker passes
                    newState.CurrentPhase = GamePhase.Defense;
                }
                else if (passAction.ActionType == PassActionType.DefenderConcedes)
                {
                    // Defender concedes
                    GameRules.ProcessRoundResult(newState, false); // Attacker wins
                    GameRules.RefillHands(newState);
                    GameRules.CheckForElimination(newState);
                    newState.CurrentPhase = GamePhase.Resolution;
                }
            }

            return newState;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Create a deep copy of game state for MCTS simulation.
    /// </summary>
    private GameState CopyGameState(GameState original)
    {
        var copy = new GameState(original.NumberOfPlayers, seed: 0)
        {
            CurrentPhase = original.CurrentPhase,
            AttackerIndex = original.AttackerIndex,
            DefenderIndex = original.DefenderIndex,
            RoundNumber = original.RoundNumber
        };

        // Copy player states
        for (int i = 0; i < original.NumberOfPlayers; i++)
        {
            copy.Players[i].Hand.Clear();
            copy.Players[i].Hand.AddRange(original.Players[i].Hand);
            copy.Players[i].IsEliminated = original.Players[i].IsEliminated;
            copy.Players[i].Ranking = original.Players[i].Ranking;
        }

        // Copy table cards
        copy.TableCards.Clear();
        copy.TableCards.AddRange(original.TableCards);

        return copy;
    }

    /// <summary>
    /// Get statistics about the MCTS tree.
    /// </summary>
    public string GetStatistics()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Total Simulations: {_totalSimulations}");
        sb.AppendLine($"Root Node Visits: {_root.VisitCount}");
        sb.AppendLine($"Root Children: {_root.Children.Count}");
        sb.AppendLine("\nOutcome Distribution:");
        for (int i = 0; i < _simulationOutcomes.Count; i++)
        {
            sb.AppendLine($"  Player {i} wins: {_simulationOutcomes[i]} ({_simulationOutcomes[i] * 100.0 / _totalSimulations:F1}%)");
        }
        return sb.ToString();
    }

    public void Reset(GameState newState)
    {
        _root = new MCTSNode(newState, newState.NumberOfPlayers);
        _totalSimulations = 0;
        for (int i = 0; i < newState.NumberOfPlayers; i++)
            _simulationOutcomes[i] = 0;
    }
}
