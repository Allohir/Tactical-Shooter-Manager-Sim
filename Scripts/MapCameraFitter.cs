using UnityEngine;

[RequireComponent(typeof(Camera))]
public class MapCameraFitter : MonoBehaviour
{
    [SerializeField] private MapDefinition map;
    [SerializeField] private float padding = 0.5f; // запас по краям в world units

    private Camera cam;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true;
    }

    private void Start()
    {
        Fit();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (cam == null) cam = GetComponent<Camera>();
        if (Application.isPlaying) return;
        // В редакторе тоже удобно обновлять
        if (map != null) Fit();
    }
#endif

    public void Fit()
    {
        if (map == null) return;

        Rect b = map.worldBounds;

        // Центрируем камеру
        transform.position = new Vector3(b.center.x, b.center.y, transform.position.z);

        // Подбираем orthographicSize так, чтобы bounds влезли с учётом aspect
        float halfH = b.height * 0.5f + padding;
        float halfW = b.width * 0.5f + padding;

        // orthographicSize = половина высоты видимой области
        // видимая половина ширины = orthographicSize * aspect
        float sizeByHeight = halfH;
        float sizeByWidth = halfW / cam.aspect;

        cam.orthographicSize = Mathf.Max(sizeByHeight, sizeByWidth);
    }

    public void SetMap(MapDefinition m)
    {
        map = m;
        Fit();
    }
}