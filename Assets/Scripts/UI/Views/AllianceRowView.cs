using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Alliance list row: every part is optional (a refresh marks what it shows; the rest is hidden) and a layout
/// group places what is shown: [number] [face / emblem / icon] [title, sub, bar, sub2] [pill] [stars] [value] [value2] [button2] [button].
/// </summary>
public class AllianceRowView : MonoBehaviour
{
    public LayoutElement layout;
    public Image background;
    public Button rowButton;
    public TMP_Text number;
    public AvatarIconView avatar;
    public EmblemView emblem;
    public GameObject iconSlot;
    public Image icon;
    public TMP_Text title, sub, sub2;
    public UiProgressBar bar;
    public Image pill;
    public TMP_Text pillText;
    public GameObject stars;
    public Image[] starImages;
    public TMP_Text value, value2;
    public Button button, button2;
    public TMP_Text buttonLabel, button2Label;

    /// <summary>Prepares a reused row. Optional parts stay active if this pass shows them again; LateUpdate hides the rest.</summary>
    public AllianceRowView Reset(float height)
    {
        // a row is reused across refreshes: put back what the last use changed
        var texts = new[] { number, title, sub, sub2, value, value2, pillText };
        if (defaults == null)
        {
            defaults = new Color[texts.Length];
            sizes = new float[texts.Length];
            for (int i = 0; i < texts.Length; i++) { defaults[i] = texts[i].color; sizes[i] = texts[i].fontSize; }
        }
        for (int i = 0; i < texts.Length; i++) { texts[i].color = defaults[i]; texts[i].fontSize = sizes[i]; }
        rowButton.onClick.RemoveAllListeners();
        layout.preferredHeight = layout.minHeight = height;
        // Don't switch parts off here. The list refreshes every second, and turning the bar or a button
        // off and straight back on restarts the bar's fill-from-empty and the button's hover / colour fade.
        pass++;
        used.Clear();
        rowButton.enabled = false;
        return this;
    }

    /// <summary>This refresh is showing the part. Turns it on only when it was actually hidden.</summary>
    public void Use(GameObject go)
    {
        if (go == null) return;
        used.Add(go);
        if (!go.activeSelf) go.SetActive(true);
    }

    Color[] defaults;
    float[] sizes;
    GameObject[] parts;
    readonly HashSet<GameObject> used = new HashSet<GameObject>();
    int pass, closed;

    void Awake()
    {
        parts = new[]
        {
            number.gameObject, avatar.gameObject, emblem.gameObject, iconSlot, sub.gameObject, sub2.gameObject,
            bar.gameObject, pill.gameObject, stars, value.gameObject, value2.gameObject, button.gameObject, button2.gameObject
        };
    }

    void LateUpdate()
    {
        if (pass == 0 || closed == pass || parts == null) return;
        closed = pass;
        for (int i = 0; i < parts.Length; i++)
        {
            var go = parts[i];
            if (go != null && !used.Contains(go) && go.activeSelf) go.SetActive(false);
        }
    }

    /// <summary>The first <paramref name="count"/> stars (the rest hidden), the first <paramref name="lit"/> of them white.</summary>
    public void ShowStars(int count, int lit, Color faint, float size = 34f)
    {
        Use(stars);
        count = Mathf.Clamp(count, 0, starImages.Length);
        for (int i = 0; i < starImages.Length; i++)
        {
            var img = starImages[i];
            img.gameObject.SetActive(i < count);
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.color = i < lit ? Color.white : faint;
        }
        Size(stars.transform, count * size + (count - 1) * 6f, 36f);
    }

    public static void Size(Component c, float w, float h)
    {
        var le = c.GetComponent<LayoutElement>();
        if (le != null) { le.preferredWidth = le.minWidth = w; le.preferredHeight = le.minHeight = h; }
        ((RectTransform)c.transform).sizeDelta = new Vector2(w, h);
    }

    public static TMP_Text Show(TMP_Text t, string text, Color? color = null)
    {
        var row = t.GetComponentInParent<AllianceRowView>(true);
        if (row != null) row.Use(t.gameObject);
        else t.gameObject.SetActive(true);
        t.text = text;
        if (color.HasValue) t.color = color.Value;
        return t;
    }
}
