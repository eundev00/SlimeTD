public class CoopGameServerConnection : GameServerConnection, ICoopGameServerConnection
{
    public CoopGameServerConnection(IResourceLoadService resourceLoadService) : base(resourceLoadService)
    {
    }
}
