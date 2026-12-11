using System.Globalization;

namespace NEXUS.WindowsForms;

internal enum ContractTask { Extract, Defend, Recover }

public sealed class NexusDailyContract
{
    public string Day { get; set; } = "";
    public bool Extracted { get; set; }
    public bool Defended { get; set; }
    public bool Recovered { get; set; }
    public bool Claimed { get; set; }

    internal bool Complete => Extracted && Defended && Recovered;

    internal void UpdateDay(DateTimeOffset now)
    {
        string day = now.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (string.CompareOrdinal(day, Day) <= 0) return;
        Day = day;
        (Extracted, Defended, Recovered, Claimed) = (false, false, false, false);
    }

    internal void Record(ContractTask task, DateTimeOffset now)
    {
        UpdateDay(now);
        switch (task)
        {
            case ContractTask.Extract: Extracted = true; break;
            case ContractTask.Defend: Defended = true; break;
            case ContractTask.Recover: Recovered = true; break;
        }
    }

    internal bool TryClaim(DateTimeOffset now)
    {
        UpdateDay(now);
        if (!Complete || Claimed) return false;
        Claimed = true;
        return true;
    }
}
