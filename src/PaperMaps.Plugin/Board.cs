namespace PaperMaps;

/// <summary>The marks of all squads that play at this moment. The server keeps them in memory only.</summary>
public sealed class Boards(Func<DateTime> now)
{
    public const int MostPlayers = 20;
    private const int MostBoards = 100;
    private static readonly TimeSpan Forgotten = TimeSpan.FromMinutes(15);
    private readonly Dictionary<string, Board> _boards = [];
    private long _versions = now().Ticks;

    /// <param name="player">Who asks, as the server knows them, so nobody can change the marks of others.</param>
    public ShareAnswer Ask(string player, ShareQuestion question)
    {
        lock (_boards)
        {
            foreach (string old in _boards.Where(entry => now() - entry.Value.Used > Forgotten).Select(entry => entry.Key).ToArray())
            {
                _boards.Remove(old);
            }

            if (question.Raid is not { Length: > 0 and <= 80 } raid)
            {
                return new ShareAnswer();
            }

            if (!_boards.TryGetValue(raid, out Board? board))
            {
                if (_boards.Count >= MostBoards)
                {
                    return new ShareAnswer();
                }

                // Versions never come back, so a game notices a new board, for example after a restart of the server.
                _boards.Add(raid, board = new Board { Version = ++_versions });
            }

            board.Used = now();
            if (question.Marks is { } marks && (board.Marks.ContainsKey(player) || board.Marks.Count < MostPlayers))
            {
                string name = question.Name is { Length: > 0 } given ? given[..Math.Min(given.Length, 40)] : "Teammate";
                board.Marks[player] = [.. marks.OfType<Mark>().Where(mark => mark.IsValid).Take(MarkBook.Most).Select(mark => new Mark { Id = mark.Id, Kind = mark.Kind, Colour = mark.Colour, Points = mark.Points, By = name })];
                board.Version = ++_versions;
            }

            return new ShareAnswer
            {
                Version = board.Version,
                SendAgain = !board.Marks.ContainsKey(player) && board.Marks.Count < MostPlayers,
                Marks = question.Version == board.Version ? null : [.. board.Marks.Where(entry => entry.Key != player).SelectMany(entry => entry.Value)],
            };
        }
    }

    private sealed class Board
    {
        public long Version { get; set; }

        public DateTime Used { get; set; }

        public Dictionary<string, List<Mark>> Marks { get; } = [];
    }
}
