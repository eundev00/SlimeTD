using UnityEngine.Splines;

// 경로마다 게임 시작 때 한 번 계산해 둔다 (스폰마다 스플라인 길이를 다시 재지 않는다)
public class SlimePath
{
    public SplineContainer Container { get; }
    public float Length { get; }
    public float LocalPerWorld { get; }
    public float GroundHeight { get; }

    public SlimePath(SplineContainer container, float groundHeight)
    {
        Container = container;
        GroundHeight = groundHeight;
        Length = container.CalculateLength(0);
        float localLength = container.Splines[0].GetLength();
        LocalPerWorld = Length > 0f ? localLength / Length : 1f;
    }
}
