using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using UnityEngine;

[ExecuteAlways]
public class MyLight2D : MonoBehaviour
{
    private static readonly List<MyLight2D> _activeLights = new();

    [Header("Light Settings")]
    [SerializeField] private Color _color = Color.white;

    [Min(0f)]
    [SerializeField] private float _intensity = 1f;

    [Min(0.1f)]
    [SerializeField] private float _radius = 5f;

    public static IReadOnlyList<MyLight2D> ActiveLights => _activeLights;

    public Color Color => _color;
    public float Intensity => _intensity;
    public float Radius => _radius;

    private void OnEnable()
    {
        if (!_activeLights.Contains(this))
            _activeLights.Add(this);
    }

    private void OnDisable()
    {
        _activeLights.Remove(this);
    }

    private void OnDestroy()
    {
        _activeLights.Remove(this);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = _color;
        Gizmos.DrawWireSphere(transform.position, _radius);
    }
}

