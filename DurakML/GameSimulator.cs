namespace DurakML;

/// <summary>
/// Runs multiple games to evaluate player strategies and collect statistics.
/// </summary>
public class GameSimulator
{
    private List<Func<int, Player>> _playerFactories;
    private List<string> _playerNames;
    private GameSimulationResults _results;

    public GameSimulator(List<Func<int, Player>> playerFactories, List<string> playerNames)
    {
        if (playerFactories.Count < 2 || playerFactories.Count > 6)
            throw new ArgumentException("Need 2-6 players");

        _playerFactories = playerFactories;
        _playerNames = playerNames;
        _results = new GameSimulationResults(playerNames.Count);
    }

    /// <summary>
    /// Run N games with the given players.
    /// </summary>
    public void RunGames(int numberOfGames, int startSeed = 0)
    {
        _results = new GameSimulationResults(_playerNames.Count);

        for (int i = 0; i < numberOfGames; i++)
        {
            var players = new List<Player>();
            for (int j = 0; j < _playerFactories.Count; j++)
            {
                players.Add(_playerFactories[j](j));
            }

            var game = new DurakGame(players, seed: startSeed + i);
            game.Play();

            // Record results
            for (int j = 0; j < _playerNames.Count; j++)
            {
                var player = game.State.Players[j];
                _results.RecordGameResult(j, player.Ranking);
            }
        }
    }

    /// <summary>
    /// Run games in parallel for faster evaluation.
    /// </summary>
    public void RunGamesParallel(int numberOfGames, int startSeed = 0)
    {
        _results = new GameSimulationResults(_playerNames.Count);

        var gamesPerThread = numberOfGames;
        var lockObj = new object();

        Parallel.For(0, numberOfGames, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
        {
            var players = new List<Player>();
            for (int j = 0; j < _playerFactories.Count; j++)
            {
                players.Add(_playerFactories[j](j));
            }

            var game = new DurakGame(players, seed: startSeed + i);
            game.Play();

            lock (lockObj)
            {
                for (int j = 0; j < _playerNames.Count; j++)
                {
                    var player = game.State.Players[j];
                    _results.RecordGameResult(j, player.Ranking);
                }
            }
        });
    }

    /// <summary>
    /// Get the simulation results.
    /// </summary>
    public GameSimulationResults GetResults()
    {
        return _results;
    }

    /// <summary>
    /// Print formatted results.
    /// </summary>
    public void PrintResults()
    {
        Console.WriteLine(_results.GetSummary(_playerNames));
    }
}

/// <summary>
/// Stores results from simulated games.
/// </summary>
public class GameSimulationResults
{
    private int[] _firstPlaceCount;
    private int[] _totalGamesPlayed;
    private double[] _averageRanking;
    private int[][] _rankingDistribution;

    public GameSimulationResults(int numberOfPlayers)
    {
        _firstPlaceCount = new int[numberOfPlayers];
        _totalGamesPlayed = new int[numberOfPlayers];
        _averageRanking = new double[numberOfPlayers];
        _rankingDistribution = new int[numberOfPlayers][];
        
        for (int i = 0; i < numberOfPlayers; i++)
        {
            _rankingDistribution[i] = new int[numberOfPlayers];
        }
    }

    public void RecordGameResult(int playerIndex, int finalRanking)
    {
        if (finalRanking <= 0)
            return;

        _totalGamesPlayed[playerIndex]++;

        if (finalRanking == 1)
            _firstPlaceCount[playerIndex]++;

        _rankingDistribution[playerIndex][finalRanking - 1]++;
    }

    public double GetWinRate(int playerIndex)
    {
        return _totalGamesPlayed[playerIndex] > 0 
            ? (double)_firstPlaceCount[playerIndex] / _totalGamesPlayed[playerIndex]
            : 0;
    }

    public double GetAverageRanking(int playerIndex)
    {
        if (_totalGamesPlayed[playerIndex] == 0)
            return 0;

        double sum = 0;
        for (int ranking = 0; ranking < _rankingDistribution[playerIndex].Length; ranking++)
        {
            sum += (ranking + 1) * _rankingDistribution[playerIndex][ranking];
        }

        return sum / _totalGamesPlayed[playerIndex];
    }

    public int GetTotalGames(int playerIndex)
    {
        return _totalGamesPlayed[playerIndex];
    }

    public int[] GetRankingDistribution(int playerIndex)
    {
        return _rankingDistribution[playerIndex];
    }

    public string GetSummary(List<string> playerNames)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("??????????????????????????????????????????????????????????");
        sb.AppendLine("?          GAME SIMULATION RESULTS                       ?");
        sb.AppendLine("??????????????????????????????????????????????????????????\n");

        for (int i = 0; i < playerNames.Count; i++)
        {
            sb.AppendLine($"Player {i}: {playerNames[i]}");
            sb.AppendLine($"  Games Played: {GetTotalGames(i)}");
            sb.AppendLine($"  Win Rate: {GetWinRate(i):P2} ({_firstPlaceCount[i]} wins)");
            sb.AppendLine($"  Average Ranking: {GetAverageRanking(i):F2}");
            
            var distribution = GetRankingDistribution(i);
            sb.Append("  Ranking Distribution: ");
            for (int r = 0; r < distribution.Length; r++)
            {
                sb.Append($"#{r + 1}={distribution[r]} ");
            }
            sb.AppendLine();
            sb.AppendLine();
        }

        return sb.ToString();
    }
}

/// <summary>
/// Helper for running tournament-style evaluations.
/// </summary>
public class TournamentEvaluator
{
    public static GameSimulationResults RunRoundRobin(
        List<(string name, Func<int, Player> factory)> players,
        int gamesPerMatchup = 10)
    {
        var allResults = new GameSimulationResults(players.Count);

        for (int i = 0; i < players.Count; i++)
        {
            for (int j = i + 1; j < players.Count; j++)
            {
                var factories = new List<Func<int, Player>>
                {
                    players[i].factory,
                    players[j].factory
                };
                var names = new List<string> { players[i].name, players[j].name };

                var simulator = new GameSimulator(factories, names);
                simulator.RunGames(gamesPerMatchup);

                var results = simulator.GetResults();
                for (int p = 0; p < 2; p++)
                {
                    var dist = results.GetRankingDistribution(p);
                    for (int r = 0; r < dist.Length; r++)
                    {
                        // Accumulate results
                        for (int k = 0; k < dist[r]; k++)
                        {
                            allResults.RecordGameResult(
                                i + (p == 0 ? 0 : (j - i)),
                                r + 1
                            );
                        }
                    }
                }
            }
        }

        return allResults;
    }
}
