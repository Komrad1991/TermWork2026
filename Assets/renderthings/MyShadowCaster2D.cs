using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class MyShadowCaster2D : MonoBehaviour
{
    private static readonly List<MyShadowCaster2D> _activeCasters = new();

    [Header("Shadow Shape")]
    [SerializeField]
    private Vector2[] _shape =
    {
        new Vector2(-0.5f, -0.5f),
        new Vector2( 0.5f, -0.5f),
        new Vector2( 0.5f,  0.5f),
        new Vector2(-0.5f,  0.5f)
    };

    [Min(0.01f)]
    [SerializeField] private float _shadowLength = 10f;

    public static IReadOnlyList<MyShadowCaster2D> ActiveCasters => _activeCasters;
    public Vector2[] Shape => _shape;
    public float ShadowLength => _shadowLength;

    private void CCWWinding()
    {
        if (_shape == null || _shape.Length < 3)
            return;

        float signedArea = 0f;
        for (int i = 0; i < _shape.Length; i++)
        {
            Vector2 a = _shape[i];
            Vector2 b = _shape[(i + 1) % _shape.Length];
            signedArea += a.x * b.y - b.x * a.y;
        }

       
        if (signedArea < 0f)
            System.Array.Reverse(_shape);
    }

    private void OnEnable()
    {
        CCWWinding();
        if (!_activeCasters.Contains(this))
            _activeCasters.Add(this);
    }
    private void OnValidate()
    {
        CCWWinding();
    }

    private void OnDisable()
    {
        _activeCasters.Remove(this);
    }

    private void OnDestroy()
    {
        _activeCasters.Remove(this);
    }

    public Vector3 GetWorldPoint(int index)
    {
        return transform.TransformPoint(_shape[index]);
    }

    public int PointCount => _shape != null ? _shape.Length : 0;

    private void OnDrawGizmos()
    {
        if (_shape == null || _shape.Length < 2)
            return;

        Gizmos.color = Color.black;

        for (int i = 0; i < _shape.Length; i++)
        {
            var a = transform.TransformPoint(_shape[i]);
            var b = transform.TransformPoint(_shape[(i + 1) % _shape.Length]);
            Gizmos.DrawLine(a, b);
        }
    }
}
