using UnityEngine;

// slot 0이 나(아래), 1이 팀원(위)이다
public class MapZone : MonoBehaviour
{
    [SerializeField] private int _slot;
    [SerializeField] private GridMapData _grid = new GridMapData();

    public int Slot => _slot;
    public GridMapData GridMapData => _grid;

    private void OnValidate()
    {
        _grid?.Revalidate();
    }
}
