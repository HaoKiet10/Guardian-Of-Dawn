using UnityEditor;
using UnityEngine;

namespace GuardianOfDawn.Editor
{
    // While the game runs, a placed tower also shows the stats it is using right now. Typing a new number
    // changes this tower only, and is gone when Play stops: the definition asset is never written to.
    [CustomEditor(typeof(Structure)), CanEditMultipleObjects]
    public class StructureEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var structure = (Structure)this.target;
            if (!Application.isPlaying || !structure.gameObject.scene.IsValid() || structure.Definition == null) return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Current stats, tier {structure.Tier} (this run only)", EditorStyles.boldLabel);
            Stat("Range", s => s.Range, (s, value) => s.SetRange(value));
            Stat("Seconds between shots", s => s.TBA, (s, value) => s.SetTBA(value));
            // A tower that deals no damage of its own (net, cryo, fortifier...) has nothing to change here.
            if (structure.Definition.DamageAt(structure.Tier) > 0f)
            {
                Stat("Damage", s => s.UnboostedDamage, (s, value) => s.SetDamage(value));
                if (structure.IsBoosted) EditorGUILayout.LabelField("Damage with supply boost", structure.Damage.ToString("0.##"));
            }
            if (GUILayout.Button("Reset to the asset's stats"))
            {
                foreach (Object o in this.targets) ((Structure)o).ResetStats();
            }
        }

        private void Stat(string label, System.Func<Structure, float> read, System.Action<Structure, float> write)
        {
            float shown = read((Structure)this.target);
            foreach (Object o in this.targets) EditorGUI.showMixedValue |= !Mathf.Approximately(read((Structure)o), shown);
            EditorGUI.BeginChangeCheck();
            float typed = EditorGUILayout.FloatField(label, shown);
            bool changed = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = false;
            if (!changed) return;
            foreach (Object o in this.targets) write((Structure)o, typed);
        }
    }
}
