using UnityEngine;

namespace PaintedSpells
{
    /// <summary>Demo scene: click a name to cast it, or let it cycle through every spell.</summary>
    public class SpellDemo : MonoBehaviour
    {
        public PaintedSpell[] spells;
        public bool autoCycle = true;
        public float pause = 0.4f;

        PaintedSpell current;
        int index;
        float wait;
        Vector2 scroll;

        void Start() => Cast(0);

        void Cast(int i)
        {
            if (spells == null || spells.Length == 0) return;
            if (current) Destroy(current.gameObject);
            index = (i + spells.Length) % spells.Length;
            var s = spells[index];
            var at = s.anchor == Anchor.Bottom ? new Vector3(0, -3f) : s.anchor == Anchor.Left ? new Vector3(-5f, 0) : Vector3.zero;
            current = PaintedSpell.Cast(s, at);
            current.destroyWhenDone = false;
            wait = current.loop ? 3f : current.duration + pause;
        }

        void Update()
        {
            if (!autoCycle) return;
            wait -= Time.deltaTime;
            if (wait <= 0) Cast(index + 1);
        }

        void OnGUI()
        {
            GUILayout.BeginArea(new Rect(10, 10, 220, Screen.height - 20));
            autoCycle = GUILayout.Toggle(autoCycle, " Auto cycle");
            scroll = GUILayout.BeginScrollView(scroll);
            for (int i = 0; i < spells.Length; i++)
                if (GUILayout.Button((i == index ? "▶ " : "") + $"{i + 1}. {spells[i].name}")) Cast(i);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
