namespace VirGo.DatabaseTests;

public sealed class MongoReplicaFactAttribute : FactAttribute
{
    public MongoReplicaFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("VIRGO_MONGO_REPLICA_URI")))
        {
            Skip = "Set VIRGO_MONGO_REPLICA_URI to a MongoDB replica set to run this database test.";
        }
    }
}
