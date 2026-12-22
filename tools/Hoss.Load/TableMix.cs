namespace Hoss.Load;

/// <summary>Which tables are bot tables (1 person + 3 bots): spread evenly, so any first n tables hold about n × share.</summary>
public static class TableMix
{
  /// <summary>Whether the table started <paramref name="index"/>-th (from 0) is a bot table, for a bot share of <paramref name="share"/>.</summary>
  public static bool IsBotTable(long index, double share) => throw new NotImplementedException();
}
