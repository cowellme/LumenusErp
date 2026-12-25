using LumenusErp.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace LumenusErp.Services.English;

// A single application instance hosts two-person rooms. Only drawing commands are replayed.
public sealed class Classroom(IDbContextFactory<ApplicationDbContext> factory)
{
    private sealed class Room
    {
        public Dictionary<Guid, (string User, Action<string> Receive)> Peers { get; } = new();
        public Queue<string> Board { get; } = new();
    }
    private readonly Dictionary<(string,string),Room> rooms = new();
    public async Task<string?> Teacher(string student,string actor)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.EnglishProfiles.Where(p => p.UserId == student && (actor == student || actor == p.TeacherId))
            .Select(p => p.TeacherId).SingleOrDefaultAsync();
    }

    public bool Join((string,string) key, Guid token, string user, Action<string> receive)
    {
        lock (rooms)
        {
            if (!rooms.TryGetValue(key,out var room)) rooms[key] = room = new();
            if (room.Peers.Values.Any(p => p.User == user)) return false;
            room.Peers[token] = (user,receive);
            foreach (var line in room.Board) receive(line);
            if (room.Peers.Count == 2)
                foreach (var p in room.Peers.Values) p.Receive("{\"type\":\"joined\"}");
            return true;
        }
    }

    public void Send((string,string) key, Guid token, JsonElement message)
    {
        if (message.ValueKind != JsonValueKind.Object || !message.TryGetProperty("type", out var type)) return;
        var kind = type.ToString();
        var raw = message.GetRawText();
        bool board = kind is "draw" or "clear";
        if (!board && kind is not ("ready" or "stop" or "offer" or "answer" or "ice")) return;
        if (raw.Length > (board ? 512 : 24000)) return;
        lock (rooms)
        {
            if (!rooms.TryGetValue(key,out var room) || !room.Peers.ContainsKey(token)) return;
            if (board)
            {
                if (kind == "clear") room.Board.Clear();
                else if (room.Board.Count >= 15000) room.Board.Dequeue();
                if (kind == "draw") room.Board.Enqueue(raw);
            }
            foreach (var peer in room.Peers)
                if (board || peer.Key != token) peer.Value.Receive(raw);
        }
    }

    public void Leave((string,string) key, Guid token)
    {
        lock (rooms)
        {
            if (!rooms.TryGetValue(key,out var room) || !room.Peers.Remove(token)) return;
            if (room.Peers.Count == 0) rooms.Remove(key);
            else foreach (var p in room.Peers.Values) p.Receive("{\"type\":\"left\"}");
        }
    }
}
