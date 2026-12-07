using Google.Cloud.Firestore;

namespace Munduruku.ImportApi.Infrastructure;

public interface IFirestoreConnectionProvider
{
    string Ambiente { get; }
    string? ProjetoId { get; }
    FirestoreDb GetDatabase();
}
