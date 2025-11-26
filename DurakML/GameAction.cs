namespace DurakML;

/// <summary>
/// Represents an action/move a player can take during the game.
/// This is used by MCTS to explore different game variations.
/// </summary>
public abstract class GameAction
{
    public int PlayerId { get; protected set; }
    public abstract string Description { get; }

    public override string ToString() => Description;
}

/// <summary>
/// Attack action: player plays a card to attack the defender.
/// </summary>
public class AttackAction : GameAction
{
    public Card Card { get; }

    public AttackAction(int playerId, Card card)
    {
        PlayerId = playerId;
        Card = card;
    }

    public override string Description => $"Player {PlayerId} attacks with {Card}";
}

/// <summary>
/// Defense action: player plays a card to defend against an attacking card.
/// </summary>
public class DefenseAction : GameAction
{
    public Card AttackingCard { get; }
    public Card DefenseCard { get; }

    public DefenseAction(int playerId, Card attackingCard, Card defenseCard)
    {
        PlayerId = playerId;
        AttackingCard = attackingCard;
        DefenseCard = defenseCard;
    }

    public override string Description => $"Player {PlayerId} defends {AttackingCard} with {DefenseCard}";
}

/// <summary>
/// Pass action: attacker ends their attack or defender concedes.
/// </summary>
public class PassAction : GameAction
{
    public PassActionType ActionType { get; }

    public PassAction(int playerId, PassActionType actionType)
    {
        PlayerId = playerId;
        ActionType = actionType;
    }

    public override string Description => ActionType switch
    {
        PassActionType.AttackerPass => $"Player {PlayerId} (Attacker) passes",
        PassActionType.DefenderConcedes => $"Player {PlayerId} (Defender) concedes",
        _ => "Unknown pass action"
    };
}

public enum PassActionType
{
    AttackerPass,
    DefenderConcedes
}

/// <summary>
/// Helper class to manage valid actions in the current game state.
/// </summary>
public class GameActionProvider
{
    public static List<GameAction> GetValidAttackActions(GameState gameState)
    {
        var actions = new List<GameAction>();

        var validCards = GameRules.GetValidAttackCards(gameState.Attacker, gameState);
        foreach (var card in validCards)
        {
            actions.Add(new AttackAction(gameState.AttackerIndex, card));
        }

        // Always allow passing
        actions.Add(new PassAction(gameState.AttackerIndex, PassActionType.AttackerPass));

        return actions;
    }

    public static List<GameAction> GetValidDefenseActions(GameState gameState, Card attackingCard)
    {
        var actions = new List<GameAction>();

        var validCards = GameRules.GetValidDefenseCards(gameState.Defender, attackingCard, gameState);
        foreach (var card in validCards)
        {
            actions.Add(new DefenseAction(gameState.DefenderIndex, attackingCard, card));
        }

        // Always allow conceding
        actions.Add(new PassAction(gameState.DefenderIndex, PassActionType.DefenderConcedes));

        return actions;
    }

    public static GameState ApplyAction(GameState state, GameAction action)
    {
        // Create a deep copy of the state
        var newState = CopyGameState(state);

        if (action is AttackAction attackAction)
        {
            newState.Attacker.RemoveCard(attackAction.Card);
            newState.TableCards.Add((attackAction.Card, null));
        }
        else if (action is DefenseAction defenseAction)
        {
            var unbeatenIndex = newState.TableCards.FindIndex(tc => tc.Defense == null);
            if (unbeatenIndex >= 0)
            {
                newState.Defender.RemoveCard(defenseAction.DefenseCard);
                var (attack, _) = newState.TableCards[unbeatenIndex];
                newState.TableCards[unbeatenIndex] = (attack, defenseAction.DefenseCard);
            }
        }
        else if (action is PassAction)
        {
            // Pass doesn't modify state directly, handled by game controller
        }

        return newState;
    }

    private static GameState CopyGameState(GameState original)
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

        // Copy deck (careful: we can't reconstruct it perfectly, so we note remaining count)
        copy.Deck.Reset(seed: 0);
        // This is a limitation - we'd need to track deck state more carefully for true deep copy
        // For MCTS, we work around this by not relying on exact deck state

        return copy;
    }
}
