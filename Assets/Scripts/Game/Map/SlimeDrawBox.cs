using UnityEngine;

// 슬라임은 이 박스 안에서만 그린다 (포탈 뒤에서 걸어 나오는 모습을 가린다). 박스 크기는 Transform 스케일이다
public class SlimeDrawBox : MonoBehaviour
{
    private static readonly int WorldToLocalId = Shader.PropertyToID("_SlimeDrawBoxWorldToLocal");
    private static readonly int EnabledId = Shader.PropertyToID("_SlimeDrawBoxEnabled");

    private void OnEnable()
    {
        Shader.SetGlobalMatrix(WorldToLocalId, transform.worldToLocalMatrix);
        Shader.SetGlobalFloat(EnabledId, 1f);
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(EnabledId, 0f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.1f, 1f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
    }
}
