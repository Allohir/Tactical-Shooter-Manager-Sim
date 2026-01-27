using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class MapBackgroundRenderer : MonoBehaviour
{
    [SerializeField] private MapDefinition map;
    [SerializeField] private int sortingOrder = -100;

    private SpriteRenderer sr;

    private void OnEnable() => Apply();
    private void OnValidate() => Apply();

    private void Apply()
    {
        sr ??= GetComponent<SpriteRenderer>();
        if (map == null) return;

        sr.sprite = map.mapSprite;
        sr.sortingOrder = sortingOrder;

        FitToBounds(map.worldBounds);
    }

    private void FitToBounds(Rect b)
    {
        transform.position = new Vector3(b.center.x, b.center.y, 0f);

        if (sr.sprite == null)
        {
            transform.localScale = Vector3.one;
            return;
        }

        Vector2 spriteSize = sr.sprite.bounds.size; // world units at scale 1
        float sx = spriteSize.x <= 0.0001f ? 1f : spriteSize.x;
        float sy = spriteSize.y <= 0.0001f ? 1f : spriteSize.y;

        transform.localScale = new Vector3(b.width / sx, b.height / sy, 1f);
    }

    public void SetMap(MapDefinition m)
    {
        map = m;
        Apply();
    }
}