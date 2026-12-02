using UnityEngine;

public class GangsterModularSetup : MonoBehaviour
{
    [Header("Mount Points")]
    public Transform headBone;
    public Vector3 hairOffset; 
    public Vector3 hairRotation;
    public Transform weaponBone; // Right hand IK target/bone

    [Header("Base Rig Reference")]
    public SkinnedMeshRenderer baseBodyMesh; // Used for BOTH bone stitching and face overlays

    public void ApplyCard(GangsterCard card)
    {
        // 1. Swap Base Body Mesh
        if (card.bodyMesh != null && baseBodyMesh != null)
        {
            baseBodyMesh.sharedMesh = card.bodyMesh;
        }

        // 2. Attach Hair
        if (card.hairPrefab != null)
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
                    hairRenderer.material = card.hairMaterial;
                }
            }
        } 

        // 3. Attach Weapon
        if (card.weaponPrefab != null)
        {
            GameObject gun = Instantiate(card.weaponPrefab, weaponBone, false);

            Weapon weaponComponent = gun.GetComponent<Weapon>();
            Npc npcLogic = GetComponent<Npc>();

            if (weaponComponent != null && npcLogic != null)
            {
                weaponComponent.SetNpc(npcLogic);
                npcLogic.weapon = weaponComponent; 
            }
        }

        // 4. Attach Clothing (Using the new reusable helper method)
        if (card.upperClothingPrefab != null) StitchClothing(card.upperClothingPrefab);
        if (card.lowerClothingPrefab != null) StitchClothing(card.lowerClothingPrefab);

        // 5. Apply Face/Skin directly to the baseBodyMesh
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

    // --- HELPER METHODS ---

    // NEW: Reusable bone-stitching method for ANY piece of clothing
    private void StitchClothing(GameObject clothingPrefab)
    {
        GameObject clothes = Instantiate(clothingPrefab, transform);
        SkinnedMeshRenderer clothRenderer = clothes.GetComponentInChildren<SkinnedMeshRenderer>();

        if (clothRenderer != null && baseBodyMesh != null)
        {
            Transform[] mappedBones = new Transform[clothRenderer.bones.Length];
            
            for (int i = 0; i < clothRenderer.bones.Length; i++)
            {
                mappedBones[i] = FindBone(baseBodyMesh.rootBone.parent, clothRenderer.bones[i].name);
            }

            clothRenderer.bones = mappedBones;
            clothRenderer.rootBone = baseBodyMesh.rootBone;

            // Delete the duplicate skeleton
            foreach (Transform child in clothes.transform)
            {
                if (child.gameObject != clothRenderer.gameObject) 
                {
                    Destroy(child.gameObject);
                }
            }
        }
    }

    private Transform FindBone(Transform root, string boneName)
    {
        if (root.name == boneName) return root;

        foreach (Transform child in root)
        {
            Transform found = FindBone(child, boneName);
            if (found != null) return found;
        }
        return null;
    }
}