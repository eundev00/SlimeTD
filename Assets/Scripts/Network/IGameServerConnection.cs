using Cysharp.Threading.Tasks;
using Google.Protobuf;
using SlimeTD.Protocol;
using UniRx;

public interface IGameServerConnection
{
    IReadOnlyReactiveProperty<bool> IsConnected { get; }

    // 서버 시계 기준 현재 시각 (Unix ms). 기기 시계가 틀려도 서버가 보낸 시각과 맞는다
    long ServerNowMs { get; }

    UniTask<bool> ConnectAsync();
    UniTask<TResponse> RequestAsync<TResponse>(MsgId requestId, IMessage request, MsgId responseId, MessageParser<TResponse> parser)
        where TResponse : IMessage<TResponse>;

    // 서버가 요청 없이 보내는 알림 (메시지 이름이 Ntf로 끝난다). 메인 스레드에서 온다
    System.IObservable<TMessage> ObserveNotification<TMessage>(MsgId id, MessageParser<TMessage> parser)
        where TMessage : IMessage<TMessage>;
}

// 협동 전투용 게임 서버 연결. 로비 서버 연결(IGameServerConnection)과 따로 있다.
// 주소는 로비가 CoopBattleMatchedNtf로 알려 주고, 접속 후 처음 보내는 요청은 CoopBattleEnterReq다 (로그인 대신)
public interface ICoopGameServerConnection : IGameServerConnection
{
    // address: TCP는 host:port, WebGL은 ws(s)://…/ws
    UniTask<bool> ConnectAsync(string address);
    void Disconnect();
}