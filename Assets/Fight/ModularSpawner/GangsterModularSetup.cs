using System.Collections.Generic;
using UnityEngine;

public class GangsterModularSetup : MonoBehaviour
{
    [Header("Testing Toggle (Enable Later When Card Cosmetics Are Final)")]
    [Tooltip("Keep OFF while testing combat & spawning so only weapons are equipped.")]
    public bool applyCosmetics = false;

    [Header("Mount Points")]
    public Transform headBone;
    public Vector3 hairOffset;
    public Vector3 hairRotation;
    public Transform weaponBone; // Right hand IK target/bone

    [Header("Base Rig Reference")]
    public SkinnedMeshRenderer baseBodyMesh; // Used for BOTH bone stitching and face overlays

    private Dictionary<string, Transform> cachedBoneMap;
    private GameObject equippedWeaponInstance;

    public void ApplyCard(GangsterCard card)
    {
        if (card == null) return;

        // Always equip the weapon from the card
        if (card.weaponPrefab != null)
        {
            EquipWeapon(card.weaponPrefab);
        }

        // Deferred until faction faces/clothes/hair pipeline is finalized
        if (applyCosmetics)
        {
            ApplyCosmetics(card);
        }
    }

    private void EquipWeapon(GameObject weaponPrefab)
    {
        if (weaponPrefab == null || weaponBone == null) return;

        Npc npcLogic = GetComponent<Npc>();

        // Cleanly detach any existing weapon on the prefab before attaching the card's weapon
        if (npcLogic != null && npcLogic.weapon != null)
        {
            GameObject oldWeaponObj = npcLogic.weapon.gameObject;
            npcLogic.weapon.SetNpc(null);
            npcLogic.weapon = null;
            if (oldWeaponObj != null) Destroy(oldWeaponObj);
        }
        else if (equippedWeaponInstance != null)
        {
            Destroy(equippedWeaponInstance);
        }

        // Preserves the weapon prefab's exact saved local position, rotation, and scale
        equippedWeaponInstance = Instantiate(weaponPrefab, weaponBone, false);

        Weapon weaponComponent = equippedWeaponInstance.GetComponentInChildren<Weapon>(true);
        if (weaponComponent != null && npcLogic != null)
        {
            weaponComponent.SetNpc(npcLogic);
            npcLogic.weapon = weaponComponent;
        }
    }

    private void ApplyCosmetics(GangsterCard card)
    {
        // 1. Swap Base Body Mesh
        if (card.bodyMesh != null && baseBodyMesh != null)
        {
            baseBodyMesh.sharedMesh = card.bodyMesh;
        }

        // 2. Attach Hair (uses sharedMaterial to preserve mobile GPU batching)
        if (card.hairPrefab != null && headBone != null)
        {
            GameObject hair = Instantiate(card.hairPrefab, headBone);
            hair.transform.localPosition = hairOffset;
            hair.transform.localEulerAngles = hairRotation;
            hair.transform.localScale = Vector3.one;

            if (card.hairMaterial != null)
            {
                Renderer hairRenderer = hair.GetComponentInChildren<Renderer>();
                if (hairRenderer != null)
                {
                    hairRenderer.sharedMaterial = card.hairMaterial;
                }
            }
        }

        // 3. Attach Clothing
        if (card.upperClothingPrefab != null) StitchClothing(card.upperClothingPrefab);
        if (card.lowerClothingPrefab != null) StitchClothing(card.lowerClothingPrefab);

        // 4. Apply Face/Skin overlays via MaterialPropertyBlock
        if (baseBodyMesh != null)
        {
            MaterialPropertyBlock propBlock = new MaterialPropertyBlock();
            baseBodyMesh.GetPropertyBlock(propBlock);

            if (card.baseSkinTex != null) propBlock.SetTexture("_BaseSkin", card.baseSkinTex);
            if (card.beardTex != null) propBlock.SetTexture("_Beard", card.beardTex);
            if (card.eyebrowTex != null) propBlock.SetTexture("_Eyebrow", card.eyebrowTex);
            if (card.mustacheTex != null) propBlock.SetTexture("_Mustache", card.mustacheTex);
            if (card.hairCapTex != null) propBlock.SetTexture("_HairCap", card.hairCapTex);

            baseBodyMesh.SetPropertyBlock(propBlock);
        }
    }

    private void StitchClothing(GameObject clothingPrefab)
    {
        if (baseBodyMesh == null || baseBodyMesh.rootBone == null) return;

        EnsureBoneMapBuilt();

        GameObject clothes = Instantiate(clothingPrefab, transform);
        SkinnedMeshRenderer clothRenderer = clothes.GetComponentInChildren<SkinnedMeshRenderer>();

        if (clothRenderer != null)
        {
            Transform[] sourceBones = clothRenderer.bones;
            Transform[] mappedBones = new Transform[sourceBones.Length];

            for (int i = 0; i < sourceBones.Length; i++)
            {
                if (sourceBones[i] != null && cachedBoneMap.TryGetValue(sourceBones[i].name, out Transform match))
                {
                    mappedBones[i] = match;
                }
            }

            clothRenderer.bones = mappedBones;
            clothRenderer.rootBone = baseBodyMesh.rootBone;

            foreach (Transform child in clothes.transform)
            {
                if (child.gameObject != clothRenderer.gameObject)
                {
                    Destroy(child.gameObject);
                }
            }
        }
    }

    private void EnsureBoneMapBuilt()
    {
        if (cachedBoneMap != null) return;

        cachedBoneMap = new Dictionary<string, Transform>(64);
        Transform rigRoot = baseBodyMesh.rootBone.parent != null ? baseBodyMesh.rootBone.parent : baseBodyMesh.rootBone;
        CacheBonesRecursive(rigRoot);
    }

    private void CacheBonesRecursive(Transform current)
    {
        if (!cachedBoneMap.ContainsKey(current.name))
        {
            cachedBoneMap.Add(current.name, current);
        }

        for (int i = 0; i < current.childCount; i++)
        {
            CacheBonesRecursive(current.GetChild(i));
        }
    }
}