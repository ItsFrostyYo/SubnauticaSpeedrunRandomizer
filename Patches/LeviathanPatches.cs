using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UWE;

namespace ItsFrosti.SpeedrunRandomizer
{
    [HarmonyPatch(typeof(VoidGhostLeviathansSpawner), "UpdateSpawn")]
    internal static class VoidLeviathanPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int found = 0;
            foreach (CodeInstruction instruction in instructions) {
                var method = instruction.operand as System.Reflection.MethodInfo;
                if (method != null && method.DeclaringType == typeof(UnityEngine.Object) && method.Name == "Instantiate" &&
                    method.IsGenericMethod && method.GetGenericArguments()[0] == typeof(GameObject) && method.GetParameters().Length == 3) {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(VoidLeviathanPatch), "Spawn");
                    found++;
                }
                yield return instruction;
            }
            if (found != 1) throw new InvalidOperationException("Expected one native Void spawn call.");
        }

        internal static GameObject Spawn(GameObject native, Vector3 position, Quaternion rotation)
        {
            string id = LeviathanHabitats.VoidId(RunManager.Current);
            GameObject prefab;
#pragma warning disable 618
            // This hook is synchronous, matching the native spawn call.
            if (id == null || !PrefabDatabase.TryGetPrefab(id, out prefab) || prefab == null)
                return UnityEngine.Object.Instantiate(native, position, rotation);
#pragma warning restore 618
            VoidGhostLeviathansSpawner owner = VoidGhostLeviathansSpawner.main;
            if (owner == null) return UnityEngine.Object.Instantiate(native, position, rotation);
            // The Void owns these temporary predators. Parenting prevents ordinary world-cell
            // registration and saved copies that could bypass the Void spawn cap on reload.
            GameObject replacement = UnityEngine.Object.Instantiate(prefab, position, rotation, owner.transform);
            replacement.AddComponent<VoidReplacement>().Owner = owner;
            return replacement;
        }
    }

    internal sealed class VoidReplacement : MonoBehaviour
    {
        internal VoidGhostLeviathansSpawner Owner;

        private void Start() { InvokeRepeating("CheckDistance", 2f, 2f); }

        private void CheckDistance()
        {
            Player player = Player.main;
            if (Owner == null || player == null || !Owner.IsPlayerInVoid() ||
                (player.transform.position - transform.position).sqrMagnitude > 180f * 180f) {
                Destroy(gameObject);
                return;
            }
            LastTarget target = GetComponent<LastTarget>();
            if (target != null) target.target = player.gameObject;
            Creature creature = GetComponent<Creature>();
            if (creature != null) creature.Aggression.Add(1f);
        }

        private void OnDestroy()
        {
            if (Owner != null) Owner.OnGhostLeviathanDestroyed(gameObject);
        }
    }

    [HarmonyPatch(typeof(ProtobufSerializer), "DeserializeIntoGameObject")]
    internal static class SwappedMushroomOrientation
    {
        private static void Postfix(UniqueIdentifier uid)
        {
            RunData run = RunManager.Current;
            if (run == null || !run.SwapMushrooms || uid == null) return;
            TechType type = CraftData.GetTechType(uid.gameObject);
            if (type != TechType.WhiteMushroom && type != TechType.AcidMushroom) return;
            if (uid.GetComponentInParent<Planter>() != null || uid.GetComponentInParent<Player>() != null) return;
            uid.transform.rotation = UprightRotation(type, uid.transform.rotation);
        }

        internal static Quaternion UprightRotation(TechType type, Quaternion rotation)
        {
            // Acid Mushroom's 2018 model is authored Z-up at the root. Deep Shroom
            // has that same quarter turn on its mesh child instead.
            Vector3 right = rotation * Vector3.right;
            float yaw = Mathf.Atan2(-right.z, right.x) * Mathf.Rad2Deg;
            float pitch = type == TechType.AcidMushroom ? -90f : 0f;
            return Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, 0f);
        }
    }
}
