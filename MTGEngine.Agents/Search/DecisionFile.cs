using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace MTGEngine.Agents.Search;

/// <summary>
/// A file of decisions written one by one as they are done, each a line of <see cref="DecisionRecord"/> in a gzip member of its own (any gzip reader takes them for one text):
/// where <see cref="GameRecordFile"/> has a game's together. A run given a file that has some goes on with it, and none is written twice. What a run stopped while writing left
/// of its last line is taken out first.
/// </summary>
public sealed class DecisionFile : IDisposable
{
    readonly HashSet<(string Game, int Number)> _there = [];
    readonly FileStream _file;

    /// <summary>The decisions the file had.</summary>
    public int Known { get; }

    /// <summary>Bytes written by this run.</summary>
    public long Bytes { get; private set; }

    public DecisionFile(string path, int seed, string teacher)
    {
        if (File.Exists(path) && new FileInfo(path).Length > 0)
        {
            // (Written anew each time: a member cut off can't be told from a whole one by its text alone.)
            var mended = path + ".tmp";
            using (var output = File.Create(mended))
            using (var file = File.OpenRead(path))
            using (var reader = new StreamReader(new GZipStream(file, CompressionMode.Decompress), new UTF8Encoding(false)))
                foreach (var line in Whole(reader))
                {
                    var (game, number, taught) = Of(line);
                    if (game.Split('-')[0] != seed.ToString() || taught != teacher)
                        throw new ArgumentException($"{path} is another run's (seed {game.Split('-')[0]}, {taught}; not {seed}, {teacher}). Give this one a file of its own.");
                    if (_there.Add((game, number)))
                        output.Write(GameRecordFile.Pack(line + "\n", packed: true));
                }
            File.Move(mended, path, overwrite: true);
        }
        Known = _there.Count;
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { } folder)
            Directory.CreateDirectory(folder);
        _file = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
    }

    /// <summary>The lines up to the first that isn't whole.</summary>
    static IEnumerable<string> Whole(StreamReader reader)
    {
        while (true)
        {
            string line;
            try
            {
                line = reader.ReadLine();
                if (line is null)
                    yield break;
                using var _ = JsonDocument.Parse(line);
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException or EndOfStreamException)
            {
                yield break;
            }
            yield return line;
        }
    }

    static (string Game, int Number, string Teacher) Of(string line)
    {
        using var json = JsonDocument.Parse(line);
        return (json.RootElement.GetProperty("game").GetString(), json.RootElement.GetProperty("d").GetInt32(), json.RootElement.GetProperty("teacher").GetString());
    }

    /// <summary>Writes a decision's line, packed (<see cref="GameRecordFile.Pack"/>); false, and nothing written, when it is there already.</summary>
    public bool Add(string game, int number, byte[] line)
    {
        lock (_file)
        {
            if (!_there.Add((game, number)))
                return false;
            _file.Write(line);
            _file.Flush();
            Bytes += line.Length;
            return true;
        }
    }

    public void Dispose() => _file.Dispose();
}
