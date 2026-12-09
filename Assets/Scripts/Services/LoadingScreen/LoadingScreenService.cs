using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

public class LoadingScreenService : ILoadingScreenService
{
    // 너무 짧게 켜졌다 꺼지면 깜빡이는 느낌이 난다
    private const float MinVisibleSeconds = 1f;

    private readonly LoadingScreenView _view;

    private float _shownAt;
    private int _showVersion;

    public LoadingScreenService(LoadingScreenView view)
    {
        _view = view;
    }

    public void Show()
    {
        _showVersion++;
        _shownAt = Time.realtimeSinceStartup;
        _view.SetVisible(true);
    }

    public void Hide()
    {
        HideAsync(_showVersion).Forget();
    }

    private async UniTaskVoid HideAsync(int version)
    {
        float remaining = MinVisibleSeconds - (Time.realtimeSinceStartup - _shownAt);
        if (remaining > 0f)
            await UniTask.Delay(TimeSpan.FromSeconds(remaining), DelayType.Realtime);

        // 기다리는 동안 다시 켜졌으면 그쪽이 끈다
        if (version != _showVersion)
            return;

        _view.SetVisible(false);
    }
}
