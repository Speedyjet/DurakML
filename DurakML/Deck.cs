namespace DurakML;

public class Deck
{
    private List<Card> _cards;
    private Random _random;

    public int RemainingCards => _cards.Count;
    public Card? TrumpCard { get; private set; }
    public Suit TrumpSuit => TrumpCard?.Suit ?? Suit.Spades;

    public Deck(int seed = 0)
    {
        _random = seed == 0 ? new Random() : new Random(seed);
        _cards = new List<Card>(52);
        Initialize();
    }

    private void Initialize()
    {
        _cards.Clear();
        foreach (Suit suit in Enum.GetValues(typeof(Suit)))
        {
            foreach (Rank rank in Enum.GetValues(typeof(Rank)))
            {
                _cards.Add(new Card(suit, rank));
            }
        }
        Shuffle();
    }

    public void Shuffle()
    {
        for (int i = _cards.Count - 1; i > 0; i--)
        {
            int randomIndex = _random.Next(i + 1);
            (_cards[i], _cards[randomIndex]) = (_cards[randomIndex], _cards[i]);
        }
    }

    public Card? DrawCard()
    {
        if (_cards.Count == 0)
            return null;

        Card card = _cards[^1];
        _cards.RemoveAt(_cards.Count - 1);
        return card;
    }

    public List<Card> DrawCards(int count)
    {
        var drawn = new List<Card>();
        for (int i = 0; i < count && _cards.Count > 0; i++)
        {
            var card = DrawCard();
            if (card.HasValue)
                drawn.Add(card.Value);
        }
        return drawn;
    }

    public Card? PeekCard()
    {
        return _cards.Count > 0 ? _cards[^1] : null;
    }

    public void SetTrumpCard(Card card)
    {
        TrumpCard = card;
    }

    public void Reset(int seed = 0)
    {
        _random = seed == 0 ? new Random() : new Random(seed);
        Initialize();
        TrumpCard = null;
    }

    public override string ToString() => $"Deck: {RemainingCards} cards remaining, Trump: {TrumpCard}";
}
