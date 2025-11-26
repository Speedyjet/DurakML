namespace DurakML;

public class GameRules
{
    public static bool CanBeatCard(Card attackingCard, Card defendingCard, Suit trumpSuit)
    {
        // A card can beat another if:
        // 1. Same suit and higher rank, OR
        // 2. Trump suit beats any non-trump
        if (defendingCard.Suit == trumpSuit)
        {
            // Defending card is trump - can only be beaten by higher trump
            return attackingCard.Suit == trumpSuit && attackingCard.Rank > defendingCard.Rank;
        }

        if (attackingCard.Suit == defendingCard.Suit)
        {
            return attackingCard.Rank > defendingCard.Rank;
        }

        // Trump beats non-trump
        return attackingCard.Suit == trumpSuit;
    }

    public static List<Card> GetValidAttackCards(PlayerState attacker, GameState gameState)
    {
        var validCards = new List<Card>();

        if (gameState.TableCards.Count == 0)
        {
            // First attack of the round - any card is valid
            return attacker.Hand.ToList();
        }

        // Subsequent attacks - card rank must match ranks already in play
        var ranksInPlay = gameState.GetRanksInPlay();
        foreach (var card in attacker.Hand)
        {
            if (ranksInPlay.Contains(card.Rank))
                validCards.Add(card);
        }

        return validCards;
    }

    public static List<Card> GetValidDefenseCards(PlayerState defender, Card attackingCard, GameState gameState)
    {
        var validCards = new List<Card>();

        foreach (var card in defender.Hand)
        {
            if (CanBeatCard(card, attackingCard, gameState.Deck.TrumpSuit))
                validCards.Add(card);
        }

        return validCards;
    }

    public static bool IsValidAttack(Card card, PlayerState attacker, GameState gameState)
    {
        if (!attacker.HasCard(card))
            return false;

        return GetValidAttackCards(attacker, gameState).Contains(card);
    }

    public static bool IsValidDefense(Card card, Card attackingCard, PlayerState defender, GameState gameState)
    {
        if (!defender.HasCard(card))
            return false;

        return GetValidDefenseCards(defender, attackingCard, gameState).Contains(card);
    }

    public static bool CanContinueAttack(GameState gameState)
    {
        // Can continue if:
        // 1. There are unbeaten cards on table, AND
        // 2. Defender still has more cards than cards on table (to maintain balance)
        int unbeatenCount = gameState.TableCards.Count(tc => tc.Defense == null);
        if (unbeatenCount == 0)
            return false;

        return gameState.Defender.Hand.Count > gameState.TableCards.Count;
    }

    public static bool AllCardsBeaten(GameState gameState)
    {
        if (gameState.TableCards.Count == 0)
            return false;

        return gameState.TableCards.All(tc => tc.Defense.HasValue);
    }

    public static int GetPlayerElimination(GameState gameState)
    {
        // Returns the index of a player who should be eliminated (has no cards and deck empty)
        // -1 if no elimination
        foreach (var player in gameState.Players)
        {
            if (!player.IsEliminated && player.Hand.Count == 0 && gameState.Deck.RemainingCards == 0)
            {
                return player.Index;
            }
        }
        return -1;
    }

    public static int? DetermineGameWinner(GameState gameState)
    {
        var activePlayers = gameState.GetActivePlayerIndices();
        
        if (activePlayers.Count == 1)
            return activePlayers[0];

        return null;
    }

    public static void ProcessRoundResult(GameState gameState, bool defenderWon)
    {
        if (defenderWon)
        {
            // Clear table, both draw cards
            gameState.ClearTable();
        }
        else
        {
            // Defender takes all cards and adds them to hand
            foreach (var (attackCard, defenseCard) in gameState.TableCards)
            {
                gameState.Defender.AddCards(new[] { attackCard });
                if (defenseCard.HasValue)
                    gameState.Defender.AddCards(new[] { defenseCard.Value });
            }
            gameState.ClearTable();
        }
    }

    public static List<Card> DealInitialHands(GameState gameState, int cardsPerPlayer = 6)
    {
        var cardsDealt = new List<Card>();
        int rounds = cardsPerPlayer;

        for (int round = 0; round < rounds; round++)
        {
            for (int i = 0; i < gameState.NumberOfPlayers; i++)
            {
                var card = gameState.Deck.DrawCard();
                if (card.HasValue)
                {
                    gameState.Players[i].AddCards(new[] { card.Value });
                    cardsDealt.Add(card.Value);
                }
            }
        }

        // Set trump card (bottom card of deck)
        var trump = gameState.Deck.PeekCard();
        if (trump.HasValue)
        {
            gameState.Deck.SetTrumpCard(trump.Value);
        }

        return cardsDealt;
    }

    public static void RefillHands(GameState gameState)
    {
        // Attacker draws first, then defender
        int attackerNeed = 6 - gameState.Attacker.Hand.Count;
        int defenderNeed = 6 - gameState.Defender.Hand.Count;

        var attackerCards = gameState.Deck.DrawCards(attackerNeed);
        gameState.Attacker.AddCards(attackerCards);

        var defenderCards = gameState.Deck.DrawCards(defenderNeed);
        gameState.Defender.AddCards(defenderCards);
    }

    public static void CheckForElimination(GameState gameState)
    {
        var activePlayers = gameState.GetActivePlayerIndices();
        int eliminatedRanking = activePlayers.Count;

        foreach (var playerIndex in activePlayers)
        {
            var player = gameState.Players[playerIndex];
            if (player.Hand.Count == 0 && gameState.Deck.RemainingCards == 0)
            {
                player.IsEliminated = true;
                player.Ranking = eliminatedRanking;
                eliminatedRanking++;
            }
        }
    }
}
