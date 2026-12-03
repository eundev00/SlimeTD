// 슬라임 상태를 누가 정하는지 맡는다 (싱글은 클라이언트 계산, 협동은 서버 값). BaseSlime은 그 결과를 그리기만 한다
public interface ISlimeBehaviour
{
    void ManagedFixedUpdate();
    void ManagedUpdate();
    void TakeDamage(DamageInfo info);
    void ApplyStatus(DamageInfo info);
}
