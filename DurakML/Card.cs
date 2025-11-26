namespace DurakML;

public enum Suit
{
    Spades = 0,
    Hearts = 1,
    Diamonds = 2,
    Clubs = 3
}

public enum Rank
{
    Two = 2,
    Three = 3,
    Four = 4,
    Five = 5,
    Six = 6,
    Seven = 7,
    Eight = 8,
    Nine = 9,
    Ten = 10,
    Jack = 11,
    Queen = 12,
    King = 13,
    Ace = 14
}

public struct Card : IEquatable<Card>
{
    public Suit Suit { get; }
    public Rank Rank { get; }

    public Card(Suit suit, Rank rank)
    {
        Suit = suit;
        Rank = rank;
    }

    public bool Equals(Card other) => Suit == other.Suit && Rank == other.Rank;
    public override bool Equals(object? obj) => obj is Card card && Equals(card);
    public override int GetHashCode() => HashCode.Combine(Suit, Rank);
    public static bool operator ==(Card left, Card right) => left.Equals(right);
    public static bool operator !=(Card left, Card right) => !left.Equals(right);

    public override string ToString() => $"{RankToChar(Rank)}{SuitToChar(Suit)}";

    private static char RankToChar(Rank rank) => rank switch
    {
        Rank.Jack => 'J',
        Rank.Queen => 'Q',
        Rank.King => 'K',
        Rank.Ace => 'A',
        _ => ((int)rank).ToString()[0]
    };

    private static char SuitToChar(Suit suit) => suit switch
    {
        Suit.Spades => '?',
        Suit.Hearts => '?',
        Suit.Diamonds => '?',
        Suit.Clubs => '?',
        _ => '?'
    };
}
