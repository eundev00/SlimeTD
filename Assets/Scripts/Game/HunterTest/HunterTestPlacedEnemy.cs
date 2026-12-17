using UnityEngine;

// 에디터에서 씬에 놓아 둔 적 하나의 이름과 자리
public class HunterTestPlacedEnemy
{
    public string Name { get; }
    public Vector3 Position { get; }
    public Quaternion Rotation { get; }

    public HunterTestPlacedEnemy(string name, Vector3 position, Quaternion rotation)
    {
        Name = name;
        Position = position;
        Rotation = rotation;
    }
}
