using Eger.Application.Exceptions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Eger.Infrastructure.Mongo;

internal static class MongoWrites
{
    // У всіх сутностей рядковий Id, який Mongo зберігає як ObjectId (див. MongoMaps).
    public static async Task InsertAsync<T>(IMongoCollection<T> collection, T entity, CancellationToken ct) where T : class
    {
        var id = typeof(T).GetProperty("Id")
            ?? throw new InvalidOperationException($"{typeof(T).Name} не має властивості Id");
        if (id.GetValue(entity) is not string value || string.IsNullOrEmpty(value))
            id.SetValue(entity, ObjectId.GenerateNewId().ToString());

        try
        {
            await collection.InsertOneAsync(entity, cancellationToken: ct);
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new AppException(409, "Запис із такими унікальними даними вже існує");
        }
    }

    public static async Task ReplaceAsync<T>(IMongoCollection<T> collection, string id, T entity, CancellationToken ct) where T : class
    {
        try
        {
            var filter = Builders<T>.Filter.Eq("_id", ObjectId.Parse(id));
            await collection.ReplaceOneAsync(filter, entity, cancellationToken: ct);
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new AppException(409, "Запис із такими унікальними даними вже існує");
        }
    }
}
