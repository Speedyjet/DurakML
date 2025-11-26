namespace DurakML;

public class DurakGame
{
    public GameState State { get; }
    public List<Player> Players { get; }
    public GameHistory History { get; }

    public DurakGame(List<Player> players, int seed = 0)
    {
        if (players.Count < 2 || players.Count > 6)
            throw new ArgumentException("Game requires 2-6 players", nameof(players));

        Players = players;
        State = new GameState(players.Count, seed);
        History = new GameHistory();
    }

    public void Initialize()
    {
        GameRules.DealInitialHands(State, 6);
        History.Log("Game initialized", State);
    }

    public bool IsGameOver => State.IsGameOver;

    public int? GetWinner()
    {
        if (State.IsGameOver)
        {
            var activeIndices = State.GetActivePlayerIndices();
            return activeIndices.Count == 1 ? activeIndices[0] : null;
        }
        return null;
    }

    public void PlayRound()
    {
        if (IsGameOver)
            return;

        PlayAttackPhase();
        
        if (!State.Attacker.IsEliminated && !State.Defender.IsEliminated)
        {
            PlayDefensePhase();
        }

        PlayResolutionPhase();
        UpdateRankings();
        MoveToNextRound();
    }

    private void PlayAttackPhase()
    {
        State.CurrentPhase = GamePhase.Attack;
        
        while (true)
        {
            var player = Players[State.AttackerIndex];
            var card = player.ChooseAttackCard(State);

            if (card == null)
            {
                // Attacker passes
                History.Log($"Attacker {player.Name} passes", State);
                break;
            }

            if (!GameRules.IsValidAttack(card.Value, State.Attacker, State))
            {
                History.Log($"Invalid attack card {card} by {player.Name}", State);
                break;
            }

            State.Attacker.RemoveCard(card.Value);
            State.TableCards.Add((card.Value, null));
            player.OnCardPlayed(card.Value);
            History.Log($"Attack card {card} played by {player.Name}", State);

            if (!GameRules.CanContinueAttack(State))
                break;
        }
    }

    private void PlayDefensePhase()
    {
        State.CurrentPhase = GamePhase.Defense;

        var defenderIndex = State.DefenderIndex;
        var defenderPlayer = Players[defenderIndex];

        while (true)
        {
            // Find unbeaten card
            var unbeatenIndex = State.TableCards.FindIndex(tc => tc.Defense == null);
            
            if (unbeatenIndex == -1)
            {
                // All cards beaten
                History.Log($"Defender {defenderPlayer.Name} beat all cards", State);
                break;
            }

            var attackCard = State.TableCards[unbeatenIndex].Attack;
            var defenseCard = defenderPlayer.ChooseDefenseCard(State, attackCard);

            if (defenseCard == null)
            {
                // Defender gives up
                History.Log($"Defender {defenderPlayer.Name} concedes", State);
                break;
            }

            if (!GameRules.IsValidDefense(defenseCard.Value, attackCard, State.Defender, State))
            {
                History.Log($"Invalid defense card {defenseCard} by {defenderPlayer.Name}", State);
                break;
            }

            State.Defender.RemoveCard(defenseCard.Value);
            State.TableCards[unbeatenIndex] = (attackCard, defenseCard.Value);
            defenderPlayer.OnCardPlayed(defenseCard.Value);
            History.Log($"Defense card {defenseCard} by {defenderPlayer.Name}", State);

            if (!defenderPlayer.ContinueDefending(State))
            {
                History.Log($"Defender {defenderPlayer.Name} chooses to take cards", State);
                break;
            }
        }
    }

    private void PlayResolutionPhase()
    {
        State.CurrentPhase = GamePhase.Resolution;

        bool defenderWon = GameRules.AllCardsBeaten(State);
        
        if (defenderWon)
        {
            History.Log($"Defender wins round", State);
            GameRules.ProcessRoundResult(State, true);
        }
        else
        {
            History.Log($"Attacker wins round, defender takes cards", State);
            GameRules.ProcessRoundResult(State, false);
        }

        // Refill hands
        GameRules.RefillHands(State);
        History.Log("Hands refilled", State);

        // Check for eliminations
        GameRules.CheckForElimination(State);
    }

    private void UpdateRankings()
    {
        for (int i = 0; i < State.NumberOfPlayers; i++)
        {
            if (State.Players[i].IsEliminated && State.Players[i].Ranking == -1)
            {
                var activeCount = State.GetActivePlayerIndices().Count;
                State.Players[i].Ranking = State.NumberOfPlayers - activeCount + 1;
            }
        }
    }

    private void MoveToNextRound()
    {
        if (IsGameOver)
        {
            State.CurrentPhase = GamePhase.GameOver;
            var activeIndices = State.GetActivePlayerIndices();
            if (activeIndices.Count == 1)
            {
                State.Players[activeIndices[0]].Ranking = 1;
            }
            return;
        }

        // Find next attacker and defender
        int nextAttackerIndex = State.GetNextActivePlayerIndex(State.AttackerIndex);
        int nextDefenderIndex = State.GetNextActivePlayerIndex(nextAttackerIndex);

        State.AttackerIndex = nextAttackerIndex;
        State.DefenderIndex = nextDefenderIndex;
        State.RoundNumber++;
        State.CurrentPhase = GamePhase.Attack;
        State.ClearTable();

        History.Log($"New round: Attacker={nextAttackerIndex}, Defender={nextDefenderIndex}", State);
    }

    public void Play()
    {
        Initialize();
        
        while (!IsGameOver)
        {
            PlayRound();
        }

        State.CurrentPhase = GamePhase.GameOver;
    }

    public int? GetGameWinner()
    {
        return GetWinner();
    }

    public string GetGameSummary()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== GAME OVER ===");
        sb.AppendLine($"Total Rounds: {State.RoundNumber}");
        
        var rankings = State.Players
            .Where(p => p.Ranking >= 0)
            .OrderBy(p => p.Ranking)
            .ToList();

        foreach (var player in rankings)
        {
            sb.AppendLine($"#{player.Ranking}: {Players[player.Index].Name}");
        }

        return sb.ToString();
    }
}

public class GameHistory
{
    public List<string> Events { get; } = new();

    public void Log(string message, GameState state)
    {
        Events.Add($"[Round {state.RoundNumber}] {message}");
    }

    public void PrintHistory()
    {
        foreach (var evt in Events)
        {
            Console.WriteLine(evt);
        }
    }

    public void Clear()
    {
        Events.Clear();
    }
}
