using UnityEngine;
using UnityEngine.Splines;

// 경로 위 거리(월드 단위)를 위치·방향으로 바꾼다. 싱글은 틱마다 거리를 더하고(Advance), 협동은 서버 거리를 바로 그린다(ApplyPose)
public class SlimePathMover
{
    private readonly Transform _transform;
    private SlimePath _path;
    private float _distance;
    private float _previousDistance;

    public bool ReachedEnd => _path != null && _distance >= _path.Length;

    public SlimePathMover(Transform transform)
    {
        _transform = transform;
    }

    public void SetPath(SlimePath path)
    {
        _path = path;
        _distance = 0f;
        _previousDistance = 0f;
        ApplyPose(0f);
    }

    public void Clear()
    {
        _path = null;
    }

    // 고정 틱마다 부른다. 멈춘 틱도 0으로 불러야 틱 사이 보간이 제자리에 선다
    public void Advance(float distance)
    {
        _previousDistance = _distance;
        _distance += distance;
    }

    // 틱 사이는 직전 틱 위치와 보간해서 그린다
    public void ApplyInterpolated(float alpha)
    {
        ApplyPose(Mathf.Lerp(_previousDistance, _distance, alpha));
    }

    public void ApplyPose(float distance)
    {
        if (_path == null)
            return;

        var container = _path.Container;
        float t = container.Splines[0].ConvertIndexUnit(Mathf.Min(distance, _path.Length) * _path.LocalPerWorld, PathIndexUnit.Distance, PathIndexUnit.Normalized);
        if (!container.Evaluate(0, t, out var position, out var tangent, out var up))
            return;

        // 높이는 스플라인이 아니라 경로의 땅 표면이다. 슬라임 메시 바닥이 피벗이라 크기·스케일과 상관없이 땅에 선다
        _transform.position = new Vector3(position.x, _path.GroundHeight, position.z);

        // 직선 경로는 탄젠트가 0이라 노트 위(시작점 포함)에서 방향이 0이 된다. 조금 옆 지점의 방향을 쓴다
        Vector3 forward = tangent;
        if (forward.sqrMagnitude <= 0.0001f)
            forward = container.EvaluateTangent(0, t < 1f ? Mathf.Min(1f, t + 0.01f) : t - 0.01f);

        if (forward.sqrMagnitude > 0.0001f)
            _transform.rotation = Quaternion.LookRotation(forward, up);
    }
}
