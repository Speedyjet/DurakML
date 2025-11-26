namespace DurakML;

public enum GamePhase
{
    Attack,
    Defense,
    Resolution,
    GameOver
}

public class GameState
{
    public int NumberOfPlayers { get; }
    public List<PlayerState> Players { get; }
    public Deck Deck { get; }
    public GamePhase CurrentPhase { get; set; }
    public int AttackerIndex { get; set; }
    public int DefenderIndex { get; set; }
    public int RoundNumber { get; set; }
    
    // Cards currently on the table: (attacking card, defending card or null if unbeaten)
    public List<(Card Attack, Card? Defense)> TableCards { get; }
    
    public GameState(int numberOfPlayers, int seed = 0)
    {
        if (numberOfPlayers < 2 || numberOfPlayers > 6)
            throw new ArgumentException("Game requires 2-6 players", nameof(numberOfPlayers));

        NumberOfPlayers = numberOfPlayers;
        Players = new List<PlayerState>();
        for (int i = 0; i < numberOfPlayers; i++)
        {
            Players.Add(new PlayerState(i));
        }

        Deck = new Deck(seed);
        CurrentPhase = GamePhase.Attack;
        AttackerIndex = 0;
        DefenderIndex = 1;
        TableCards = new List<(Card, Card?)>();
        RoundNumber = 0;
    }

    public PlayerState Attacker => Players[AttackerIndex];
    public PlayerState Defender => Players[DefenderIndex];
    public PlayerState? NextAttacker => GetNextActivePlayer(AttackerIndex);
    public int ActivePlayerCount => Players.Count(p => !p.IsEliminated);
    public bool IsGameOver => ActivePlayerCount <= 1;

    public List<int> GetActivePlayerIndices()
    {
        return Enumerable.Range(0, NumberOfPlayers)
            .Where(i => !Players[i].IsEliminated)
            .ToList();
    }

    public PlayerState GetPlayer(int index) => Players[index % NumberOfPlayers];

    public PlayerState? GetNextActivePlayer(int currentIndex)
    {
        for (int i = 1; i < NumberOfPlayers; i++)
        {
            int nextIndex = (currentIndex + i) % NumberOfPlayers;
            if (!Players[nextIndex].IsEliminated)
                return Players[nextIndex];
        }
        return null;
    }

    public int GetNextActivePlayerIndex(int currentIndex)
    {
        for (int i = 1; i < NumberOfPlayers; i++)
        {
            int nextIndex = (currentIndex + i) % NumberOfPlayers;
            if (!Players[nextIndex].IsEliminated)
                return nextIndex;
        }
        return -1;
    }

    public void ClearTable()
    {
        TableCards.Clear();
    }

    public int GetMaxTableCards()
    {
        // Maximum cards on table = defender's hand size
        return Math.Max(1, Defender.Hand.Count);
    }

    public List<Rank> GetRanksInPlay()
    {
        var ranks = new HashSet<Rank>();
        foreach (var (attack, defense) in TableCards)
        {
            ranks.Add(attack.Rank);
            if (defense.HasValue)
                ranks.Add(defense.Value.Rank);
        }
        return ranks.ToList();
    }

    public bool CanAddNewAttackCard(Card card)
    {
        if (TableCards.Count >= GetMaxTableCards())
            return false;

        if (TableCards.Count == 0)
            return true;

        var ranksInPlay = GetRanksInPlay();
        return ranksInPlay.Contains(card.Rank);
    }

    public void MoveToNextRound()
    {
        RoundNumber++;
        AttackerIndex = GetNextActivePlayerIndex(AttackerIndex);
        DefenderIndex = GetNextActivePlayerIndex(DefenderIndex);
        CurrentPhase = GamePhase.Attack;
        ClearTable();
    }

    public override string ToString()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Round {RoundNumber} | Phase: {CurrentPhase}");
        sb.AppendLine($"Attacker: Player {AttackerIndex} ({Attacker.Hand.Count} cards)");
        sb.AppendLine($"Defender: Player {DefenderIndex} ({Defender.Hand.Count} cards)");
        sb.AppendLine($"Trump Suit: {Deck.TrumpSuit}");
        sb.AppendLine($"Deck: {Deck.RemainingCards} cards");
        sb.AppendLine($"Table Cards: {TableCards.Count}");
        return sb.ToString();
    }
}

public class PlayerState
{
    public int Index { get; }
    public List<Card> Hand { get; }
    public bool IsEliminated { get; set; }
    public int Ranking { get; set; } // 0 = winner, 1 = second, etc.

    public PlayerState(int index)
    {
        Index = index;
        Hand = new List<Card>();
        IsEliminated = false;
        Ranking = -1;
    }

    public void AddCards(IEnumerable<Card> cards)
    {
        Hand.AddRange(cards);
    }

    public bool HasCard(Card card) => Hand.Contains(card);

    public void RemoveCard(Card card)
    {
        Hand.Remove(card);
    }

    public void RemoveCards(IEnumerable<Card> cards)
    {
        foreach (var card in cards)
            Hand.Remove(card);
    }

    public override string ToString() => $"Player {Index}: {Hand.Count} cards | Eliminated: {IsEliminated}";
}
