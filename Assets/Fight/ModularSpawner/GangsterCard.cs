using UnityEngine;

[CreateAssetMenu(fileName = "NewGangsterCard", menuName = "Apradh/Gangster Card")]
public class GangsterCard : ScriptableObject
{
    [Header("Identity & Stats")]
    public string gangsterName;
    

    [Header("Cosmetics")]
    public Mesh bodyMesh;
    public GameObject hairPrefab;
    public Material hairMaterial;
    public GameObject upperClothingPrefab;
    public GameObject lowerClothingPrefab;


    [Header("Facial Overlays")]
    public Texture2D baseSkinTex;
    public Texture2D beardTex;
    public Texture2D eyebrowTex;
    public Texture2D mustacheTex;
    public Texture2D hairCapTex;


    [Header("Combat Loadout")]
    public GameObject weaponPrefab;
}