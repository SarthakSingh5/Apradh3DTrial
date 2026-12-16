using UnityEngine;
using UnityEngine.AI;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class AiStateDebugGizmos : MonoBehaviour
{
    [SerializeField] private bool showLabel = true;
    [SerializeField] private bool showPath = true;
    [SerializeField] private float labelHeight = 2.25f;

#if UNITY_EDITOR
    private Dog dog;
    private static GUIStyle labelStyle;

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying) return;

        if (dog == null) dog = GetComponentInChildren<Dog>();
        if (dog == null || dog.npc == null || !dog.npc.Alive) return;

        string mainState = dog.stateMachine != null ? dog.stateMachine.currentState.ToString() : "None";
        string subState = dog.debugSubState;
        Color stateColor = GetStateColor(mainState, subState);

        // 1. Color-coded dot above head
        Vector3 headPos = dog.npc.transform.position + Vector3.up * labelHeight;
        Gizmos.color = stateColor;
        Gizmos.DrawSphere(headPos - Vector3.up * 0.15f, 0.12f);

        // 2. Live NavMesh path (great for verifying Cyan Room-Wrap Flanks)
        if (showPath && dog.agent != null && dog.agent.enabled && dog.agent.hasPath)
        {
            Vector3[] corners = dog.agent.path.corners;
            Gizmos.color = stateColor;
            for (int i = 1; i < corners.Length; i++)
            {
                Gizmos.DrawLine(corners[i - 1] + Vector3.up * 0.15f, corners[i] + Vector3.up * 0.15f);
            }
            if (corners.Length > 0)
            {
                Gizmos.DrawWireSphere(corners[corners.Length - 1] + Vector3.up * 0.15f, 0.25f);
            }
        }

        // 3. Floating state & status readout
        if (showLabel)
        {
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
            }

            labelStyle.normal.textColor = stateColor;

            string stateLine = string.IsNullOrEmpty(subState) ? mainState : $"{mainState} [{subState}]";
            string sightTag = (dog.targeting != null && dog.targeting.TargetInSight) ? "SIGHT" : "NO-LOS";
            string moveTag = dog.npc.isRelocating ? "SPRINT" : (dog.npc.isCrouching ? "CROUCH" : "FIGHT");
            string text = $"{stateLine}\n{moveTag} | {sightTag} | P:{dog.npc.combatPressure:0.00}";

            Handles.Label(headPos, text, labelStyle);
        }
    }

    private Color GetStateColor(string mainState, string subState)
    {
        if (mainState == "EngageTarget")
        {
            switch (subState)
            {
                case "Skirmish": return Color.green;
                case "WideFlank": return Color.cyan;
                case "AggressiveRush": return Color.red;
                case "PressureBreak": return Color.yellow;
                case "Thinking": return Color.gray;
            }
        }

        if (mainState == "Cover") return new Color(0.4f, 0.7f, 1f);
        if (mainState == "Investigate") return new Color(1f, 0.55f, 0f);
        if (mainState == "Ambush") return Color.magenta;
        return Color.white;
    }
#endif
}