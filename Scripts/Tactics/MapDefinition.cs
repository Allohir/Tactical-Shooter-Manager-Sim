using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class MapSite
{
    public string id = "A";              // "A", "B", ...
    public Vector2 positionN = new(0.5f, 0.5f); // 0..1
}

[CreateAssetMenu(menuName = "Tactics/Map Definition")]
public class MapDefinition : ScriptableObject
{
    public string mapId = "map_001";
    public Sprite mapSprite;

    public Rect worldBounds = new Rect(-10, -6, 20, 12);

    public List<MapSite> sites = new()
    {
        new MapSite { id = "A", positionN = new Vector2(0.70f, 0.50f) }
    };

    public Vector2 NormalizedToWorld(Vector2 n)
    {
        float x = Mathf.Lerp(worldBounds.xMin, worldBounds.xMax, Mathf.Clamp01(n.x));
        float y = Mathf.Lerp(worldBounds.yMin, worldBounds.yMax, Mathf.Clamp01(n.y));
        return new Vector2(x, y);
    }

    public Vector2 WorldToNormalized(Vector2 w)
    {
        float nx = Mathf.InverseLerp(worldBounds.xMin, worldBounds.xMax, w.x);
        float ny = Mathf.InverseLerp(worldBounds.yMin, worldBounds.yMax, w.y);
        return new Vector2(Mathf.Clamp01(nx), Mathf.Clamp01(ny));
    }

    public bool TryGetSiteWorld(string id, out Vector2 worldPos)
    {
        if (sites != null)
        {
            for (int i = 0; i < sites.Count; i++)
            {
                if (string.Equals(sites[i].id, id, StringComparison.OrdinalIgnoreCase))
                {
                    worldPos = NormalizedToWorld(sites[i].positionN);
                    return true;
                }
            }
        }

        worldPos = default;
        return false;
    }
}