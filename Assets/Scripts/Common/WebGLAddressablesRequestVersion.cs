#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.AddressableAssets;

// Addressables 카탈로그(settings.json, catalog.bin)는 빌드마다 이름이 같아서, GitHub Pages 캐시(10분)의 옛 카탈로그가 지운 번들을 가리킬 수 있다.
// 이름이 해시인 번들은 두고 나머지 요청에만 빌드 GUID를 붙인다. Addressables 초기화보다 먼저 걸어야 한다.
public static class WebGLAddressablesRequestVersion
{
    private const string BundleExtension = ".bundle";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        string version = Uri.EscapeDataString(Application.buildGUID);
        Addressables.WebRequestOverride = request =>
        {
            string url = request.url;
            int query = url.IndexOf('?');
            string path = query >= 0 ? url.Substring(0, query) : url;
            if (path.EndsWith(BundleExtension, StringComparison.OrdinalIgnoreCase))
                return;

            request.url = url + (query >= 0 ? "&" : "?") + "v=" + version;
        };
    }
}
#endif
