namespace MTGEngine.Agents.Search;

/// <summary>
/// The jobs a run has on the workers, in a small file beside its record (<c>FILE.jobs</c>). A run stopped from outside can't end them, and
/// they would hold their slots until their batches are played: the same command, started again, finds them here and ends them first.
/// Lines are only added (<c>+ MACHINE JOB</c> as one starts, <c>- MACHINE JOB</c> as it ends), so that a run stopped while writing loses no
/// more than its last line; with nothing left the file goes. (No other run's jobs can be ended by it: a job's number is random and the
/// record can be written by one run at a time, so whoever reads this file has the record to itself.)
/// </summary>
public sealed class JobLedger
{
    readonly string _path;
    readonly List<(string Machine, string Job)> _open = [];

    public JobLedger(string path)
    {
        _path = path;
        if (!File.Exists(path))
            return;
        foreach (var line in File.ReadAllLines(path))
            if (line.Split(' ') is [var what, { Length: > 0 } machine, { Length: > 0 } job])
                if (what == "+")
                    _open.Add((machine, job));
                else if (what == "-")
                    _open.Remove((machine, job));
    }

    /// <summary>The jobs started and not known to have ended.</summary>
    public IReadOnlyList<(string Machine, string Job)> Open
    {
        get { lock (_open) return [.. _open]; }
    }

    public void Started(string machine, string job)
    {
        lock (_open)
        {
            _open.Add((machine, job));
            // (On a line of its own, whatever a run stopped while writing left.)
            File.AppendAllText(_path, $"\n+ {machine} {job}\n");
        }
    }

    public void Ended(string machine, string job)
    {
        lock (_open)
        {
            if (!_open.Remove((machine, job)))
                return;
            if (_open.Count == 0)
                File.Delete(_path);
            else
                File.AppendAllText(_path, $"\n- {machine} {job}\n");
        }
    }
}
