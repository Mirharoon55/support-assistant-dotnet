using System.Numerics.Tensors;
using System.Runtime.InteropServices;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.AI;

namespace SupportAssistant.Api;

public record EmbeddingPrefixes(string Query, string Document);

/// <summary>
/// Passages and their embeddings in one SQLite table. A search compares the question with every passage,
/// which is simple and fast enough for thousands of passages. Use a vector index when there are far more.
/// </summary>
public class KnowledgeBase(string connectionString, IEmbeddingGenerator<string, Embedding<float>> embeddings, EmbeddingPrefixes prefixes)
{
    public void CreateSchema()
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Passages (
                Document  TEXT    NOT NULL,
                Number    INTEGER NOT NULL,
                Text      TEXT    NOT NULL,
                Embedding BLOB    NOT NULL,
                PRIMARY KEY (Document, Number));
            """;
        command.ExecuteNonQuery();
    }

    /// <summary>Adds a document. A document with the same title is replaced, so old rules never stay behind.</summary>
    public async Task<int> AddAsync(string title, string text, CancellationToken ct)
    {
        var passages = Chunker.Split(text);
        // The embeddings are created before the transaction starts, so a slow model never holds the database lock.
        var vectors = await embeddings.GenerateAsync(passages.Select(p => $"{prefixes.Document}{title}\n{p}"), cancellationToken: ct);

        await using var db = Open();
        await using var transaction = await db.BeginTransactionAsync(ct);
        await using (var delete = db.CreateCommand())
        {
            delete.CommandText = "DELETE FROM Passages WHERE Document = $document";
            delete.Parameters.AddWithValue("$document", title);
            await delete.ExecuteNonQueryAsync(ct);
        }
        for (var i = 0; i < passages.Count; i++)
        {
            await using var insert = db.CreateCommand();
            insert.CommandText = "INSERT INTO Passages (Document, Number, Text, Embedding) VALUES ($document, $number, $text, $embedding)";
            insert.Parameters.AddWithValue("$document", title);
            insert.Parameters.AddWithValue("$number", i + 1);
            insert.Parameters.AddWithValue("$text", passages[i]);
            insert.Parameters.AddWithValue("$embedding", MemoryMarshal.AsBytes(vectors[i].Vector.Span).ToArray());
            await insert.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return passages.Count;
    }

    public async Task<IReadOnlyList<ScoredPassage>> SearchAsync(string question, int count, CancellationToken ct)
    {
        var query = await embeddings.GenerateVectorAsync(prefixes.Query + question, cancellationToken: ct);
        var found = new List<ScoredPassage>();

        await using var db = Open();
        await using var select = db.CreateCommand();
        select.CommandText = "SELECT Document, Number, Text, Embedding FROM Passages";
        await using var reader = await select.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var vector = MemoryMarshal.Cast<byte, float>(reader.GetFieldValue<byte[]>(3));
            if (vector.Length != query.Length)
                throw new InvalidOperationException("The stored embeddings come from another model. Add the documents again.");
            found.Add(new(new(reader.GetString(0), reader.GetInt32(1), reader.GetString(2)),
                TensorPrimitives.CosineSimilarity(query.Span, vector)));
        }
        return [.. found.OrderByDescending(p => p.Score).Take(count)];
    }

    private SqliteConnection Open()
    {
        var db = new SqliteConnection(connectionString);
        db.Open();
        return db;
    }
}
