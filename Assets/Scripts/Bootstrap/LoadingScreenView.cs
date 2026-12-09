using UnityEngine;

public class LoadingScreenView : MonoBehaviour
{
    [SerializeField] private GameObject _root;

    private void Start()
    {
        if (_root == null)
            Debug.Log("[LoadingScreenView] 참조가 연결되지 않았습니다.", this);
    }

    public void SetVisible(bool visible)
    {
        if (_root != null)
            _root.SetActive(visible);
    }
}
