using System.Collections.Generic;
using UnityEngine;

[ExecuteInEditMode]
public class AiSensor : MonoBehaviour
{
    public float distance = 25f;
    public float angle = 90f;
    public float height = 2.5f;
    public Color meshColor = Color.red;

    [Header("Mobile Optimization & Eye Height")]
    public int scanFrequency = 7;
    public float eyeHeight = 1.35f;
    public float targetChestHeight = 1.2f;

    public LayerMask layers;
    public LayerMask occlusionLayers;

    public List<GameObject> Objects
    {
        get
        {
            objects.RemoveAll(obj => !obj);
            return objects;
        }
    }

    private readonly List<GameObject> objects = new List<GameObject>(32);
    private readonly Collider[] colliders = new Collider[64];
    private Mesh mesh;
    private int count;
    private float scanInterval;
    private float scanTimer;
    private int characterLayer = -1;
    private GameObject selfRoot;

    private void Awake()
    {
        characterLayer = LayerMask.NameToLayer("Character");
        selfRoot = TeamBlackboard.ResolveCharacterRoot(transform);
        scanInterval = 1.0f / Mathf.Max(1, scanFrequency);
    }

    private void Start()
    {
        if (selfRoot == null) selfRoot = TeamBlackboard.ResolveCharacterRoot(transform);
        scanInterval = 1.0f / Mathf.Max(1, scanFrequency);
        scanTimer = Random.Range(0f, scanInterval);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        scanTimer -= Time.deltaTime;
        if (scanTimer <= 0f)
        {
            scanTimer += scanInterval;
            Scan();
        }
    }

    private void Scan()
    {
        if (selfRoot == null) selfRoot = TeamBlackboard.ResolveCharacterRoot(transform);

        count = Physics.OverlapSphereNonAlloc(
            transform.position,
            distance,
            colliders,
            layers,
            QueryTriggerInteraction.Collide
        );

        objects.Clear();

        for (int i = 0; i < count; ++i)
        {
            Collider col = colliders[i];
            if (col == null) continue;

            GameObject obj = col.gameObject;
            GameObject rootObj = TeamBlackboard.ResolveCharacterRoot(obj.transform);

            if (rootObj == null || obj == gameObject || rootObj == selfRoot) continue;
            if (objects.Contains(rootObj)) continue;
            if (rootObj.TryGetComponent(out Npc targetNpc) && !targetNpc.Alive) continue;

            if (IsInSight(rootObj))
            {
                objects.Add(rootObj);
            }
        }
    }

    public bool IsInSight(GameObject rootObj)
    {
        Vector3 origin = transform.position + Vector3.up * eyeHeight;
        Vector3 dest = rootObj.transform.position + Vector3.up * targetChestHeight;
        Vector3 direction = dest - origin;

        if (direction.y > height || direction.y < -height)
        {
            return false;
        }

        Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
        Vector3 flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z);
        if (flatDir.sqrMagnitude > 0.0001f && Vector3.Angle(flatDir, flatForward) > angle)
        {
            return false;
        }

        if (Physics.Linecast(origin, dest, occlusionLayers))
        {
            return false;
        }

        return true;
    }

    public int FilterEnemies(GameObject[] buffer, TeamIdentifier myTeam)
    {
        if (characterLayer < 0) characterLayer = LayerMask.NameToLayer("Character");

        int found = 0;
        for (int i = 0; i < objects.Count; i++)
        {
            GameObject obj = objects[i];
            if (obj == null || obj.layer != characterLayer) continue;

            if (myTeam != null)
            {
                TeamIdentifier targetTeam = TeamBlackboard.ResolveTeam(obj);
                if (targetTeam != null && targetTeam.team == myTeam.team)
                {
                    continue;
                }
            }

            buffer[found++] = obj;
            if (found == buffer.Length) break;
        }

        return found;
    }

    public int Filter(GameObject[] buffer, string layerName)
    {
        int layer = LayerMask.NameToLayer(layerName);
        int found = 0;

        for (int i = 0; i < objects.Count; i++)
        {
            GameObject obj = objects[i];
            if (obj != null && obj.layer == layer)
            {
                buffer[found++] = obj;
                if (found == buffer.Length) break;
            }
        }

        return found;
    }

    /*
    public int FilterCovers(Collider[] buffer, LayerMask layer)
    {
        int count = 0;
        foreach (var col in colliders)
        {
            if (col != null && col.gameObject.layer == layer)
            {
                buffer[count++] = col;
            }
            if (buffer.Length == count) break;
        }
        return count;
    }
    */

    private Mesh CreateWedgeMesh()
    {
        Mesh wedgeMesh = new Mesh();

        int segments = 10;
        int numTriangles = (segments * 4) + 4;
        int numVertices = numTriangles * 3;

        Vector3[] vertices = new Vector3[numVertices];
        int[] triangles = new int[numVertices];

        Vector3 bottomCenter = Vector3.zero;
        Vector3 bottomLeft = Quaternion.Euler(0, -angle, 0) * Vector3.forward * distance;
        Vector3 bottomRight = Quaternion.Euler(0, angle, 0) * Vector3.forward * distance;

        Vector3 topCenter = bottomCenter + Vector3.up * height;
        Vector3 topRight = bottomRight + Vector3.up * height;
        Vector3 topLeft = bottomLeft + Vector3.up * height;

        int vert = 0;

        vertices[vert++] = bottomCenter;
        vertices[vert++] = bottomLeft;
        vertices[vert++] = topLeft;
        vertices[vert++] = topLeft;
        vertices[vert++] = topCenter;
        vertices[vert++] = bottomCenter;

        vertices[vert++] = bottomCenter;
        vertices[vert++] = topCenter;
        vertices[vert++] = topRight;
        vertices[vert++] = topRight;
        vertices[vert++] = bottomRight;
        vertices[vert++] = bottomCenter;

        float currentAngle = -angle;
        float deltaAngle = (angle * 2f) / segments;

        for (int i = 0; i < segments; ++i)
        {
            bottomLeft = Quaternion.Euler(0, currentAngle, 0) * Vector3.forward * distance;
            bottomRight = Quaternion.Euler(0, currentAngle + deltaAngle, 0) * Vector3.forward * distance;

            topRight = bottomRight + Vector3.up * height;
            topLeft = bottomLeft + Vector3.up * height;

            vertices[vert++] = bottomLeft;
            vertices[vert++] = bottomRight;
            vertices[vert++] = topRight;
            vertices[vert++] = topRight;
            vertices[vert++] = topLeft;
            vertices[vert++] = bottomLeft;

            vertices[vert++] = topCenter;
            vertices[vert++] = topLeft;
            vertices[vert++] = topRight;

            vertices[vert++] = bottomCenter;
            vertices[vert++] = bottomRight;
            vertices[vert++] = bottomLeft;

            currentAngle += deltaAngle;
        }

        for (int i = 0; i < numVertices; ++i)
        {
            triangles[i] = i;
        }

        wedgeMesh.vertices = vertices;
        wedgeMesh.triangles = triangles;
        wedgeMesh.RecalculateNormals();

        return wedgeMesh;
    }

    private void OnValidate()
    {
        scanFrequency = Mathf.Max(1, scanFrequency);
        mesh = CreateWedgeMesh();
        scanInterval = 1.0f / scanFrequency;
    }

    private void OnDrawGizmos()
    {
        if (mesh)
        {
            Gizmos.color = meshColor;
            Gizmos.DrawMesh(mesh, transform.position, transform.rotation);
        }
    }
}