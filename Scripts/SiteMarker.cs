using UnityEngine;

[ExecuteAlways]
public class SiteMarker : MonoBehaviour
{
    [SerializeField] private MapDefinition map;
    [SerializeField] private string siteId = "A";

    private void OnEnable() => Apply();
    private void OnValidate() => Apply();

    private void Apply()
    {
        if (map == null) return;

        if (map.TryGetSiteWorld(siteId, out var w))
            transform.position = new Vector3(w.x, w.y, 0f);
    }

    public void SetMap(MapDefinition m)
    {
        map = m;
        Apply();
    }
}