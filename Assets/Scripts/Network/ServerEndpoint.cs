using System;
using UnityEngine;

public static class ServerEndpoint
{
    private const string ServerParameter = "server";

    // WebGL은 터널 주소가 바뀌어도 다시 빌드하지 않도록 페이지 URL의 ?server=wss://…/ws로 받는다
    public static bool TryResolve(ServerConfig config, out string address)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        address = GetQueryParameter(Application.absoluteURL, ServerParameter);
#else
        address = config != null ? $"{config.TcpHost}:{config.TcpPort}" : null;
#endif
        return !string.IsNullOrEmpty(address);
    }

    // 협동 게임 서버 주소. server_host가 비면 로비에 접속한 주소의 호스트를 쓴다
    public static bool TryResolveGame(ServerConfig config, SlimeTD.Protocol.CoopBattleMatchedNtf matched, out string address)
    {
        address = null;
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!string.IsNullOrEmpty(matched.WebSocketUrl))
        {
            address = matched.WebSocketUrl;
            return true;
        }

        string lobby = GetQueryParameter(Application.absoluteURL, ServerParameter);
        if (matched.WebSocketPort <= 0 || string.IsNullOrEmpty(lobby) || !Uri.TryCreate(lobby, UriKind.Absolute, out var lobbyUri))
            return false;

        string host = string.IsNullOrEmpty(matched.ServerHost) ? lobbyUri.Host : matched.ServerHost;
        string path = string.IsNullOrEmpty(matched.WebSocketPath) ? "/ws" : matched.WebSocketPath;
        address = $"{lobbyUri.Scheme}://{host}:{matched.WebSocketPort}{path}";
#else
        string host = string.IsNullOrEmpty(matched.ServerHost) ? config?.TcpHost : matched.ServerHost;
        if (!string.IsNullOrEmpty(host) && matched.TcpPort > 0)
            address = $"{host}:{matched.TcpPort}";
#endif
        return !string.IsNullOrEmpty(address);
    }

    public static IServerTransport CreateTransport()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return new WebSocketServerTransport();
#else
        return new TcpServerTransport();
#endif
    }

    private static string GetQueryParameter(string pageUrl, string name)
    {
        int start = pageUrl.IndexOf('?');
        if (start < 0)
            return null;

        int end = pageUrl.IndexOf('#', start);
        string query = end < 0 ? pageUrl.Substring(start + 1) : pageUrl.Substring(start + 1, end - start - 1);

        foreach (string pair in query.Split('&'))
        {
            int separator = pair.IndexOf('=');
            if (separator > 0 && pair.Substring(0, separator) == name)
                return Uri.UnescapeDataString(pair.Substring(separator + 1));
        }

        return null;
    }
}