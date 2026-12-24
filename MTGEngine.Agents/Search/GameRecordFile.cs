using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace MTGEngine.Agents.Search;

/// <summary>
/// The file an arena records its games in (<c>record=FILE</c>): the lines of <see cref="DecisionRecord"/>, a game's
/// together, written when the game ends. A name ending in <c>.gz</c> is packed, each game a gzip member of its own (any gzip reader
/// takes them for one text). A run given a file that has games in it goes on with it: those games aren't played again, and a game cut off
/// at the end, by a run stopped while writing, is taken out first.
/// </summary>
public sealed class GameRecordFile : IDisposable
{
    readonly FileStream _file;
    readonly bool _packed;

    /// <summary>What a game's first line says of it: the player deciding, whether they won, and who played with what.</summary>
    public sealed record Known(int Player, double Won, int Turns, string Teacher, string Own, string Theirs);

    /// <summary>The games the file had, by number.</summary>
    public IReadOnlyDictionary<int, Known> Before { get; }

    /// <summary>Games and bytes written by this run.</summary>
    public int Games { get; private set; }
    public long Bytes { get; private set; }

    public GameRecordFile(string path, int seed)
    {
        _packed = path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase);
        var before = new Dictionary<int, Known>();
        if (File.Exists(path) && new FileInfo(path).Length > 0)
        {
            var mended = path + ".tmp";
            var whole = Read(path, seed, before, mended);
            if (!whole)
                File.Move(mended, path, overwrite: true);
            File.Delete(mended);
        }
        Before = before;
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { } folder)
            Directory.CreateDirectory(folder);
        _file = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
    }

    /// <summary>
    /// Reads the games into <paramref name="games"/>; false when the file didn't end on a whole game, and then <paramref name="mended"/>
    /// holds the whole ones. A packed member ends with its text's length, so a last game cut off is known by it. A plain file can't tell:
    /// its last game is taken out always, and played again.
    /// </summary>
    bool Read(string path, int seed, Dictionary<int, Known> games, string mended)
    {
        var whole = true;
        using (var output = File.Create(mended))
        {
            using var file = File.OpenRead(path);
            using Stream unpacked = _packed ? new GZipStream(file, CompressionMode.Decompress) : file;
            using var reader = new StreamReader(unpacked, new UTF8Encoding(false));
            string current = null;
            var lines = new StringBuilder();
            void End()
            {
                if (current is null)
                    return;
                var text = lines.ToString();
                var first = text[..text.IndexOf('\n')];
                var name = current.Split('-');
                if (name[0] != seed.ToString())
                    throw new ArgumentException($"{path} holds games of seed {name[0]}, not {seed}: a run goes on only with its own file.");
                if (!games.TryAdd(int.Parse(name[1]), Of(first)))
                    throw new InvalidOperationException($"{path} has game {current} twice.");
                output.Write(Pack(text, _packed));
            }
            try
            {
                while (reader.ReadLine() is { } line)
                {
                    var name = Game(line);
                    if (name != current)
                    {
                        End();
                        (current, _) = (name, lines.Clear());
                    }
                    lines.Append(line).Append('\n');
                }
            }
            catch (Exception e) when (e is InvalidDataException or EndOfStreamException)
            {
                whole = false;
            }
            if (_packed && whole && current is not null)
            {
                using var tail = File.OpenRead(path);
                tail.Seek(-4, SeekOrigin.End);
                var length = new byte[4];
                tail.ReadExactly(length);
                whole = BitConverter.ToUInt32(length) == Encoding.UTF8.GetByteCount(lines.ToString());
            }
            else
                whole = false;
            if (whole)
                End();
        }
        return whole;
    }

    static Known Of(string line)
    {
        using var json = JsonDocument.Parse(line);
        var x = json.RootElement;
        // (A leaf says less.)
        string Text(string name, int? at = null) => x.TryGetProperty(name, out var value) ? (at is { } i ? value[i] : value).GetString() : null;
        return new(x.GetProperty("player").GetInt32(), x.TryGetProperty("won", out var won) && won.ValueKind == JsonValueKind.Number ? won.GetDouble() : 0.5, x.TryGetProperty("turns", out var turns) ? turns.GetInt32() : 0, Text("teacher"), Text("decks", 0), Text("decks", 1));
    }

    /// <summary>The game a line is of, "1-23".</summary>
    static string Game(string line)
    {
        const string Key = "\"game\":\"";
        var at = line.IndexOf(Key, StringComparison.Ordinal);
        if (at < 0 || line.IndexOf('"', at + Key.Length) is var end && end < 0)
            throw new InvalidDataException("a line that isn't a decision");
        return line[(at + Key.Length)..end];
    }

    public static byte[] Pack(string lines, bool packed)
    {
        var bytes = Encoding.UTF8.GetBytes(lines);
        if (!packed)
            return bytes;
        using var memory = new MemoryStream();
        using (var zip = new GZipStream(memory, CompressionLevel.Optimal))
            zip.Write(bytes);
        return memory.ToArray();
    }

    /// <summary>Writes a game's lines (packed), in one piece.</summary>
    public void Add(byte[] packed)
    {
        var bytes = packed;
        if (!_packed)
        {
            using var text = new MemoryStream();
            using (var zip = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress))
                zip.CopyTo(text);
            bytes = text.ToArray();
        }
        lock (_file)
        {
            _file.Write(bytes);
            _file.Flush();
            (Games, Bytes) = (Games + 1, Bytes + bytes.Length);
        }
    }

    public void Dispose() => _file.Dispose();
}
