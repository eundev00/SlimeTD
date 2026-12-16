using UnityEngine;

// 적은 이 박스 안에서만 그린다 (포탈 뒤에서 걸어 나오는 모습을 가린다). 적 머티리얼이 프로젝트 툰 셰이더일 때만 잘린다. 박스는 같은 오브젝트의 BoxCollider로 정한다
// 콜라이더는 Trigger + Ignore Raycast 레이어로 두어 레이캐스트·충돌에 걸리지 않게 한다
[RequireComponent(typeof(BoxCollider))]
public class EnemyVisibleBox : MonoBehaviour
{
    private static readonly int WorldToLocalId = Shader.PropertyToID("_SlimeVisibleBoxWorldToLocal");
    private static readonly int EnabledId = Shader.PropertyToID("_SlimeVisibleBoxEnabled");

    private const int IgnoreRaycastLayer = 2;

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        gameObject.layer = IgnoreRaycastLayer;
    }

    private void OnEnable()
    {
        var box = GetComponent<BoxCollider>();

        // 셰이더는 단위 박스(-0.5~0.5)로 판정하므로 콜라이더 Center·Size를 행렬에 넣어 넘긴다
        var boxToWorld = transform.localToWorldMatrix * Matrix4x4.TRS(box.center, Quaternion.identity, box.size);
        Shader.SetGlobalMatrix(WorldToLocalId, boxToWorld.inverse);
        Shader.SetGlobalFloat(EnabledId, 1f);
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(EnabledId, 0f);
    }
}
