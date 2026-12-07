using System.Collections.Generic;

public static class DataKeys
{
    public const string GradeStyle = "GradeStyle";
    public const string ServerConfig = "ServerConfig";

    public static readonly Dictionary<string, string> DataPaths = new Dictionary<string, string>()
    {
        { GradeStyle, "Assets/SODatas/Config/GradeStyle.asset" },
        { ServerConfig, "Assets/SODatas/Config/ServerConfig.asset" },
    };

    public static string GetDataPath(string key)
    {
        return DataPaths.TryGetValue(key, out var path) ? path : string.Empty;
    }
}
