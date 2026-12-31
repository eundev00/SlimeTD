using UniRx;

public interface IUnitInteractionHandler
{
    IReadOnlyReactiveProperty<bool> IsSelected { get; }

    void Select();
    void Deselect();
}
