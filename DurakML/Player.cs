namespace DurakML;

public abstract class Player
{
    public int Index { get; }
    public string Name { get; set; }

    protected Player(int index, string name = "")
    {
        Index = index;
        Name = string.IsNullOrEmpty(name) ? $"Player{index}" : name;
    }

    /// <summary>
    /// Choose a card to attack with. Returns null to pass/end attack.
    /// </summary>
    public abstract Card? ChooseAttackCard(GameState gameState);

    /// <summary>
    /// Choose a card to defend with against the attacking card.
    /// Returns null to concede the round.
    /// </summary>
    public abstract Card? ChooseDefenseCard(GameState gameState, Card attackingCard);

    /// <summary>
    /// Decide whether to continue defending or take the cards.
    /// Returns true to continue defending, false to take cards.
    /// </summary>
    public abstract bool ContinueDefending(GameState gameState);

    /// <summary>
    /// Called when a card is played by this player.
    /// </summary>
    public virtual void OnCardPlayed(Card card) { }

    /// <summary>
    /// Called at the start of a new round.
    /// </summary>
    public virtual void OnRoundStart(GameState gameState) { }

    /// <summary>
    /// Called at the end of a round.
    /// </summary>
    public virtual void OnRoundEnd(GameState gameState, bool won) { }

    public override string ToString() => Name;
}

public class PassivePlayer : Player
{
    private Random _random;

    public PassivePlayer(int index, string name = "", int seed = 0) : base(index, name)
    {
        _random = seed == 0 ? new Random() : new Random(seed);
    }

    public override Card? ChooseAttackCard(GameState gameState)
    {
        var validCards = GameRules.GetValidAttackCards(gameState.Attacker, gameState);
        return validCards.Count > 0 ? validCards[_random.Next(validCards.Count)] : null;
    }

    public override Card? ChooseDefenseCard(GameState gameState, Card attackingCard)
    {
        var validCards = GameRules.GetValidDefenseCards(gameState.Defender, attackingCard, gameState);
        return validCards.Count > 0 ? validCards[_random.Next(validCards.Count)] : null;
    }

    public override bool ContinueDefending(GameState gameState)
    {
        // Continue defending if all cards are beaten
        return GameRules.AllCardsBeaten(gameState);
    }
}

public class ConservativePlayer : Player
{
    private Random _random;

    public ConservativePlayer(int index, string name = "", int seed = 0) : base(index, name)
    {
        _random = seed == 0 ? new Random() : new Random(seed);
    }

    public override Card? ChooseAttackCard(GameState gameState)
    {
        var validCards = GameRules.GetValidAttackCards(gameState.Attacker, gameState);
        
        if (validCards.Count == 0)
            return null;

        // Prefer to play low cards first (strategy: save high cards)
        validCards.Sort((a, b) => a.Rank.CompareTo(b.Rank));
        return validCards[0];
    }

    public override Card? ChooseDefenseCard(GameState gameState, Card attackingCard)
    {
        var validCards = GameRules.GetValidDefenseCards(gameState.Defender, attackingCard, gameState);
        
        if (validCards.Count == 0)
            return null;

        // Prefer to beat with lowest valid card
        validCards.Sort((a, b) => a.Rank.CompareTo(b.Rank));
        return validCards[0];
    }

    public override bool ContinueDefending(GameState gameState)
    {
        // Continue if all are beaten, otherwise consider giving up if too many cards
        if (GameRules.AllCardsBeaten(gameState))
            return true;

        // Give up if defender has too few cards to handle more attacks
        int unbeatenCount = gameState.TableCards.Count(tc => tc.Defense == null);
        return gameState.Defender.Hand.Count > unbeatenCount + 2;
    }
}

public class AggressivePlayer : Player
{
    private Random _random;

    public AggressivePlayer(int index, string name = "", int seed = 0) : base(index, name)
    {
        _random = seed == 0 ? new Random() : new Random(seed);
    }

    public override Card? ChooseAttackCard(GameState gameState)
    {
        var validCards = GameRules.GetValidAttackCards(gameState.Attacker, gameState);
        
        if (validCards.Count == 0)
            return null;

        // Prefer to play high cards first (strategy: use strong cards to force defender)
        validCards.Sort((a, b) => b.Rank.CompareTo(a.Rank));
        return validCards[0];
    }

    public override Card? ChooseDefenseCard(GameState gameState, Card attackingCard)
    {
        var validCards = GameRules.GetValidDefenseCards(gameState.Defender, attackingCard, gameState);
        
        if (validCards.Count == 0)
            return null;

        // Use highest card to beat (waste high cards to defend)
        validCards.Sort((a, b) => b.Rank.CompareTo(a.Rank));
        return validCards[0];
    }

    public override bool ContinueDefending(GameState gameState)
    {
        // Only continue if all beaten - otherwise take the cards aggressively
        return GameRules.AllCardsBeaten(gameState);
    }
}
