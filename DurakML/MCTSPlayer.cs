namespace DurakML;

/// <summary>
/// Player that uses Monte Carlo Tree Search to decide moves.
/// Much stronger than heuristic players.
/// </summary>
public class MCTSPlayer : Player
{
    private MonteCarloTreeSearch? _mcts;
    public int SimulationsPerMove { get; set; } = 500;
    public double ExplorationConstant { get; set; } = Math.Sqrt(2);

    public MCTSPlayer(int index, string name = "", int simulationsPerMove = 500, int seed = 0) 
        : base(index, name)
    {
        SimulationsPerMove = simulationsPerMove;
        Name = string.IsNullOrEmpty(name) ? $"MCTS{index}" : name;
    }

    public override Card? ChooseAttackCard(GameState gameState)
    {
        _mcts = new MonteCarloTreeSearch(gameState, seed: 0)
        {
            SimulationsPerMove = SimulationsPerMove,
            ExplorationConstant = ExplorationConstant
        };

        var validCards = GameRules.GetValidAttackCards(gameState.Attacker, gameState);
        if (validCards.Count == 0)
            return null;

        // Create attack actions for MCTS
        var attackActions = validCards.Select(card => new AttackAction(Index, card)).Cast<GameAction>().ToList();
        attackActions.Add(new PassAction(Index, PassActionType.AttackerPass));

        var bestAction = _mcts.FindBestAction(attackActions);
        
        if (bestAction is AttackAction attackAction)
            return attackAction.Card;

        return null;
    }

    public override Card? ChooseDefenseCard(GameState gameState, Card attackingCard)
    {
        _mcts = new MonteCarloTreeSearch(gameState, seed: 0)
        {
            SimulationsPerMove = SimulationsPerMove,
            ExplorationConstant = ExplorationConstant
        };

        var validCards = GameRules.GetValidDefenseCards(gameState.Defender, attackingCard, gameState);
        if (validCards.Count == 0)
            return null;

        // Create defense actions for MCTS
        var defenseActions = validCards
            .Select(card => new DefenseAction(Index, attackingCard, card))
            .Cast<GameAction>()
            .ToList();
        defenseActions.Add(new PassAction(Index, PassActionType.DefenderConcedes));

        var bestAction = _mcts.FindBestAction(defenseActions);

        if (bestAction is DefenseAction defenseAction)
            return defenseAction.DefenseCard;

        return null;
    }

    public override bool ContinueDefending(GameState gameState)
    {
        // Continue if all cards beaten
        return GameRules.AllCardsBeaten(gameState);
    }
}

/// <summary>
/// Enhanced MCTS Player that caches the MCTS tree across moves within a round.
/// More efficient than creating new tree for each decision.
/// </summary>
public class CachedMCTSPlayer : Player
{
    private MonteCarloTreeSearch? _currentMcts;
    private GameState? _lastGameState;
    public int SimulationsPerMove { get; set; } = 500;
    public double ExplorationConstant { get; set; } = Math.Sqrt(2);

    public CachedMCTSPlayer(int index, string name = "", int simulationsPerMove = 500, int seed = 0)
        : base(index, name)
    {
        SimulationsPerMove = simulationsPerMove;
        Name = string.IsNullOrEmpty(name) ? $"MCTSCached{index}" : name;
    }

    public override Card? ChooseAttackCard(GameState gameState)
    {
        // Reset MCTS if game state is new
        if (_lastGameState == null || !AreStatesEquivalent(_lastGameState, gameState))
        {
            _currentMcts = new MonteCarloTreeSearch(gameState, seed: 0)
            {
                SimulationsPerMove = SimulationsPerMove,
                ExplorationConstant = ExplorationConstant
            };
            _lastGameState = gameState;
        }

        var validCards = GameRules.GetValidAttackCards(gameState.Attacker, gameState);
        if (validCards.Count == 0)
            return null;

        var attackActions = validCards.Select(card => new AttackAction(Index, card)).Cast<GameAction>().ToList();
        attackActions.Add(new PassAction(Index, PassActionType.AttackerPass));

        var bestAction = _currentMcts.FindBestAction(attackActions);

        if (bestAction is AttackAction attackAction)
            return attackAction.Card;

        return null;
    }

    public override Card? ChooseDefenseCard(GameState gameState, Card attackingCard)
    {
        if (_lastGameState == null || !AreStatesEquivalent(_lastGameState, gameState))
        {
            _currentMcts = new MonteCarloTreeSearch(gameState, seed: 0)
            {
                SimulationsPerMove = SimulationsPerMove,
                ExplorationConstant = ExplorationConstant
            };
            _lastGameState = gameState;
        }

        var validCards = GameRules.GetValidDefenseCards(gameState.Defender, attackingCard, gameState);
        if (validCards.Count == 0)
            return null;

        var defenseActions = validCards
            .Select(card => new DefenseAction(Index, attackingCard, card))
            .Cast<GameAction>()
            .ToList();
        defenseActions.Add(new PassAction(Index, PassActionType.DefenderConcedes));

        var bestAction = _currentMcts.FindBestAction(defenseActions);

        if (bestAction is DefenseAction defenseAction)
            return defenseAction.DefenseCard;

        return null;
    }

    public override bool ContinueDefending(GameState gameState)
    {
        return GameRules.AllCardsBeaten(gameState);
    }

    public override void OnRoundEnd(GameState gameState, bool won)
    {
        // Clear cache at round end
        _currentMcts = null;
        _lastGameState = null;
    }

    private bool AreStatesEquivalent(GameState state1, GameState state2)
    {
        return state1.AttackerIndex == state2.AttackerIndex &&
               state1.DefenderIndex == state2.DefenderIndex &&
               state1.RoundNumber == state2.RoundNumber;
    }
}
