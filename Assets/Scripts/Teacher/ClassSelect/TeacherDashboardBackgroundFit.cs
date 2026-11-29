using UnityEngine;
using UnityEngine.UI;

// Fill without distortion, with overscan for the existing background parallax.
[RequireComponent(typeof(Image))]
public sealed class TeacherDashboardBackgroundFit : MonoBehaviour
{
    private void LateUpdate()
    {
        var image = GetComponent<Image>();
        var rect = (RectTransform)transform;
        if (image.sprite == null || !(rect.parent is RectTransform parent)) return;
        Vector2 viewport = parent.rect.size;
        Vector2 source = image.sprite.rect.size;
        if (source.x <= 0 || source.y <= 0) return;
        float scale = Mathf.Max((viewport.x + 100f) / source.x, (viewport.y + 100f) / source.y);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = source * scale - viewport;
    }
}
