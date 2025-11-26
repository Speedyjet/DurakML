namespace DurakML;

/// <summary>
/// Tracks detailed metrics for evaluating player strategies over time.
/// Useful for monitoring MCTS vs policy network performance during training.
/// </summary>
public class EvaluationMetrics
{
    public string EvaluationName { get; set; }
    public DateTime StartTime { get; set; }
    public int TotalGames { get; set; }
    public List<IterationMetrics> IterationHistory { get; } = new();
    public List<string> PlayerNames { get; }

    public EvaluationMetrics(string name, List<string> playerNames)
    {
        EvaluationName = name;
        PlayerNames = playerNames;
        StartTime = DateTime.Now;
    }

    public void RecordIteration(int iterationNumber, GameSimulationResults results)
    {
        var metrics = new IterationMetrics
        {
            IterationNumber = iterationNumber,
            Timestamp = DateTime.Now,
            PlayerMetrics = new List<PlayerIterationMetrics>()
        };

        for (int i = 0; i < PlayerNames.Count; i++)
        {
            metrics.PlayerMetrics.Add(new PlayerIterationMetrics
            {
                PlayerIndex = i,
                PlayerName = PlayerNames[i],
                WinRate = results.GetWinRate(i),
                AverageRanking = results.GetAverageRanking(i),
                GamesPlayed = results.GetTotalGames(i),
                RankingDistribution = results.GetRankingDistribution(i).ToList()
            });
        }

        IterationHistory.Add(metrics);
        TotalGames += results.GetTotalGames(0);
    }

    public string GetSummary()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("??????????????????????????????????????????????????????????");
        sb.AppendLine($"? EVALUATION: {EvaluationName.PadRight(42)} ?");
        sb.AppendLine("??????????????????????????????????????????????????????????\n");

        sb.AppendLine($"Start Time: {StartTime:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Total Games: {TotalGames}");
        sb.AppendLine($"Iterations: {IterationHistory.Count}");

        if (IterationHistory.Count > 0)
        {
            var latestIteration = IterationHistory[^1];
            sb.AppendLine($"\nLatest Results (Iteration {latestIteration.IterationNumber}):");
            sb.AppendLine(latestIteration.ToString());
        }

        return sb.ToString();
    }

    public string GetTrendAnalysis()
    {
        if (IterationHistory.Count < 2)
            return "Not enough data for trend analysis";

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("\n??????????????????????????????????????????????????????????");
        sb.AppendLine("?          TREND ANALYSIS                                ?");
        sb.AppendLine("??????????????????????????????????????????????????????????\n");

        var firstIteration = IterationHistory[0];
        var latestIteration = IterationHistory[^1];

        for (int i = 0; i < PlayerNames.Count; i++)
        {
            var firstMetric = firstIteration.PlayerMetrics[i];
            var latestMetric = latestIteration.PlayerMetrics[i];

            double winRateChange = latestMetric.WinRate - firstMetric.WinRate;
            double rankingChange = latestMetric.AverageRanking - firstMetric.AverageRanking;

            sb.AppendLine($"Player {i}: {PlayerNames[i]}");
            sb.AppendLine($"  Win Rate: {firstMetric.WinRate:P2} ? {latestMetric.WinRate:P2} ({winRateChange:+P2;-P2;0%})");
            sb.AppendLine($"  Avg Ranking: {firstMetric.AverageRanking:F2} ? {latestMetric.AverageRanking:F2} ({rankingChange:+F2;-F2})");
            sb.AppendLine();
        }

        return sb.ToString();
    }

    public void SaveToFile(string filename)
    {
        using var writer = new System.IO.StreamWriter(filename);
        writer.WriteLine($"Evaluation: {EvaluationName}");
        writer.WriteLine($"Start Time: {StartTime:yyyy-MM-dd HH:mm:ss}");
        writer.WriteLine($"Total Games: {TotalGames}");
        writer.WriteLine($"Players: {string.Join(", ", PlayerNames)}");
        writer.WriteLine();

        foreach (var iteration in IterationHistory)
        {
            writer.WriteLine($"Iteration {iteration.IterationNumber} - {iteration.Timestamp:HH:mm:ss}");
            foreach (var playerMetric in iteration.PlayerMetrics)
            {
                writer.WriteLine($"  {playerMetric.PlayerName}: WinRate={playerMetric.WinRate:P2}, AvgRanking={playerMetric.AverageRanking:F2}");
            }
        }
    }
}

public class IterationMetrics
{
    public int IterationNumber { get; set; }
    public DateTime Timestamp { get; set; }
    public List<PlayerIterationMetrics> PlayerMetrics { get; set; } = new();

    public override string ToString()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var metric in PlayerMetrics)
        {
            sb.AppendLine($"  {metric.PlayerName}:");
            sb.AppendLine($"    Win Rate: {metric.WinRate:P2}");
            sb.AppendLine($"    Average Ranking: {metric.AverageRanking:F2}");
            sb.AppendLine($"    Games: {metric.GamesPlayed}");
        }
        return sb.ToString();
    }
}

public class PlayerIterationMetrics
{
    public int PlayerIndex { get; set; }
    public string PlayerName { get; set; } = "";
    public double WinRate { get; set; }
    public double AverageRanking { get; set; }
    public int GamesPlayed { get; set; }
    public List<int> RankingDistribution { get; set; } = new();
}

/// <summary>
/// Compares two sets of evaluation results.
/// </summary>
public class EvaluationComparison
{
    public EvaluationMetrics Baseline { get; }
    public EvaluationMetrics Candidate { get; }

    public EvaluationComparison(EvaluationMetrics baseline, EvaluationMetrics candidate)
    {
        Baseline = baseline;
        Candidate = candidate;
    }

    public string GetComparison()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("??????????????????????????????????????????????????????????");
        sb.AppendLine("?          EVALUATION COMPARISON                         ?");
        sb.AppendLine("??????????????????????????????????????????????????????????\n");

        var baselineLatest = Baseline.IterationHistory[^1];
        var candidateLatest = Candidate.IterationHistory[^1];

        sb.AppendLine($"Baseline ({Baseline.EvaluationName}) vs Candidate ({Candidate.EvaluationName})\n");

        for (int i = 0; i < Baseline.PlayerNames.Count; i++)
        {
            var baselineMetric = baselineLatest.PlayerMetrics[i];
            var candidateMetric = candidateLatest.PlayerMetrics[i];

            sb.AppendLine($"Player: {Baseline.PlayerNames[i]}");
            sb.AppendLine($"  Win Rate:      {baselineMetric.WinRate:P2} ? {candidateMetric.WinRate:P2} " +
                           $"({candidateMetric.WinRate - baselineMetric.WinRate:+P2;-P2;0%})");
            sb.AppendLine($"  Avg Ranking:   {baselineMetric.AverageRanking:F2} ? {candidateMetric.AverageRanking:F2} " +
                           $"({candidateMetric.AverageRanking - baselineMetric.AverageRanking:+F2;-F2})");
            sb.AppendLine();
        }

        return sb.ToString();
    }
}
