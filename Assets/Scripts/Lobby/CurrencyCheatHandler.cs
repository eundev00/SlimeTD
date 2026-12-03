using System;
using Cysharp.Threading.Tasks;
using MessagePipe;
using VContainer.Unity;

// TODO: 개발용. 에너지 충전 팝업이 생기면 에너지 버튼은 그쪽으로 연결한다
// 에너지 표시를 누르면 최대치까지 채우고, 팩 티켓 표시(헌터 팩 팝업)를 누르면 티켓을 더한다
public class CurrencyCheatHandler : IStartable, IDisposable
{
    private const int PackTicketCheatAmount = 100;

    private readonly ISubscriber<CurrencyViewClickedEvent> _clickedSubscriber;
    private readonly ICheatService _cheatService;
    private readonly IAccountService _accountService;
    private IDisposable _subscription;
    private bool _requesting;

    public CurrencyCheatHandler(ISubscriber<CurrencyViewClickedEvent> clickedSubscriber, ICheatService cheatService, IAccountService accountService)
    {
        _clickedSubscriber = clickedSubscriber;
        _cheatService = cheatService;
        _accountService = accountService;
    }

    public void Start()
    {
        _subscription = _clickedSubscriber.Subscribe(HandleClicked);
    }

    public void Dispose()
    {
        _subscription?.Dispose();
    }

    private void HandleClicked(CurrencyViewClickedEvent e)
    {
        switch (e.Type)
        {
            case CurrencyType.Energy:
                int missing = _accountService.EnergyMax.Value - _accountService.Energy.Value;
                if (missing > 0)
                    AddItemAsync(CurrencyType.Energy, missing).Forget();
                break;
            case CurrencyType.PackTicket:
                AddItemAsync(CurrencyType.PackTicket, PackTicketCheatAmount).Forget();
                break;
        }
    }

    private async UniTaskVoid AddItemAsync(CurrencyType type, long amount)
    {
        if (_requesting)
            return;

        _requesting = true;
        try
        {
            await _cheatService.AddItemAsync(type, amount);
        }
        finally
        {
            _requesting = false;
        }
    }
}
