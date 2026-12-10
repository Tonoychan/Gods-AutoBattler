using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Named references into a prefab, for screens with many parts (the Alliance windows): code finds each part by
/// name instead of a field per part. Rename or move parts freely in the prefab; keep the names in this list.
/// </summary>
public class UiRefs : MonoBehaviour
{
    [Serializable]
    public struct Ref
    {
        public string name;
        public UnityEngine.Object target;
    }

    public List<Ref> refs = new List<Ref>();
    Dictionary<string, UnityEngine.Object> map;

    public void Add(string name, UnityEngine.Object target) => refs.Add(new Ref { name = name, target = target });

    public T Get<T>(string name) where T : UnityEngine.Object
    {
        if (map == null)
        {
            map = new Dictionary<string, UnityEngine.Object>();
            foreach (var r in refs) map[r.name] = r.target;
        }
        if (map.TryGetValue(name, out var o) && o != null)
        {
            if (o is T t) return t;
            var go = o is GameObject g ? g : o is Component c ? c.gameObject : null;
            if (go != null)
            {
                if (typeof(T) == typeof(GameObject)) return go as T;
                var comp = go.GetComponent(typeof(T));
                if (comp != null) return (T)(UnityEngine.Object)comp;
            }
        }
        Debug.LogError($"{name}: no UI part called '{name}' in {gameObject.name}'s UiRefs", this);
        return null;
    }

    public TMP_Text Text(string name) => Get<TMP_Text>(name);
    public Button Button(string name) => Get<Button>(name);
    public Image Image(string name) => Get<Image>(name);
    public RectTransform Rect(string name) => Get<RectTransform>(name);
    public GameObject Go(string name) => Get<GameObject>(name);
}
