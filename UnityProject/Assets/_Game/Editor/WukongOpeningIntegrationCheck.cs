using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Zaomeng;

[InitializeOnLoad]
public static class WukongOpeningIntegrationCheck
{
    static WukongOpeningIntegrationCheck() { EditorApplication.update += Tick; }
    static readonly MethodInfo Request = typeof(TravelCombat).GetMethod("RequestNormalAttack", BindingFlags.Instance | BindingFlags.NonPublic);

    static readonly int[] Actions = {1,2,3,11,10};
    static readonly int[] Durations = {30,12,26,22,44};
    static readonly int[] Buffer = {1,9,11,10};
    static readonly int[] Cases = {1,2,3,5};
    static readonly List<int> Observed = new List<int>();
    static int scenario, lastAction;
    static bool queued;
    static Damageable target;
    static int targetHits;
    static double deadline;

    public static void Begin()
    {
        var clips = AssetDatabase.FindAssets("t:Model", new[]{"Assets/_Game/Resources/WukongComboOpening"})
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p=>p).ToArray();
        if (clips.Length != 2) { Fail("expected 5 FBX, found " + clips.Length); return; }
        for (int i = 0; i < clips.Length; i++)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(clips[i]);
            var defaults = importer.defaultClipAnimations;
            if (defaults.Length != 1) { Fail("expected one take: " + clips[i]); return; }
            var name = System.IO.Path.GetFileNameWithoutExtension(clips[i]);
            if (importer.clipAnimations.Length != 1 || importer.clipAnimations[0].name != name)
            {
                defaults[0].name = name;
                defaults[0].loopTime = false;
                importer.clipAnimations = defaults;
                importer.SaveAndReimport();
            }
            var clip = AssetDatabase.LoadAllAssetsAtPath(clips[i]).OfType<AnimationClip>()
                .FirstOrDefault(c=>c.legacy && !c.name.StartsWith("__preview__"));
            if (clip == null || clip.name != name || Mathf.Abs(clip.length - Durations[i]/24f) > 0.01f)
            { Fail("bad clip " + clips[i] + " " + (clip ? clip.length.ToString() : "missing")); return; }
            Debug.Log("COMBO QA import " + clip.name + " " + clip.length);
        }
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/NineHeaven_Travel.unity");
        foreach (var checkpoint in UnityEngine.Object.FindObjectsOfType<CheckpointManager>()) checkpoint.enabled = false;
        SessionState.SetBool("WukongOpeningIntegrationCheck", true);
        EditorApplication.isPlaying = true;
    }

    static void Tick()
    {
        if (!SessionState.GetBool("WukongOpeningIntegrationCheck",false) || !EditorApplication.isPlaying) return;
        try
        {
            if (deadline == 0) deadline = EditorApplication.timeSinceStartup + 45;
            if (EditorApplication.timeSinceStartup > deadline) { Fail("runtime timeout"); return; }
            var c = UnityEngine.Object.FindObjectOfType<TravelCombat>();
            if (!c || Time.timeSinceLevelLoad < 0.5f) return;
            c.GetComponent<Damageable>().invulnerable = true;
            if (scenario == Cases.Length)
            {
                Debug.Log("COMBO QA PASS all scenarios");
                SessionState.SetBool("WukongOpeningIntegrationCheck", false);
                EditorApplication.Exit(0);
                return;
            }
            if (!c.IsAttacking)
            {
                if (Observed.Count > 0)
                {
                    if (!Observed.SequenceEqual(Actions.Take(Cases[scenario])) || c.ComboIndex != 0)
                    { Fail("scenario " + scenario + " saw " + string.Join(",", Observed)); return; }
                    if (scenario == 0 && targetHits != 1) { Fail("single sweep damaged target " + targetHits + " times"); return; }
                    if (scenario == 0)
                    {
                        UnityEngine.Object.Destroy(target.gameObject);
                        Debug.Log("COMBO QA PASS hit window and per-strike damage dedupe");
                    }
                    Debug.Log("COMBO QA PASS scenario " + scenario + " stages " + string.Join(",", Observed));
                    scenario++;
                    Observed.Clear();
                    lastAction = 0;
                    queued = false;
                    return;
                }
                Request.Invoke(c, null);
                if (scenario == 0 && !target)
                {
                    var go = new GameObject("Combo QA target");
                    go.transform.SetParent(c.transform, true);
                    go.transform.position = c.transform.position + Vector3.up + c.AttackFacing;
                    go.AddComponent<SphereCollider>().radius = 0.6f;
                    target = go.AddComponent<Damageable>();
                    target.invulnerableAfterHit = 0f;
                    target.Damaged += _ =>
                    {
                        targetHits++;
                        float frame = c.ActionPhase01 * Durations[0];
                        if (frame < 13.99f || frame > 20.5f) Fail("damage outside sweep hit window " + frame);
                    };
                    Physics.SyncTransforms();
                }
                return;
            }
            if (lastAction != c.CurrentAction)
            {
                lastAction = c.CurrentAction;
                Observed.Add(lastAction);
                queued = false;
                if (!c.UsesAuthoredSweep) { Fail("procedural fallback stage " + lastAction); return; }
                if (scenario == 4) for (int i=0;i<8;i++) Request.Invoke(c, null);
            }
            int stage = Observed.Count - 1;
            if (stage < 4 && !queued && c.ActionPhase01 * Durations[stage] >= Buffer[stage])
            {
                if (scenario == 5)
                {
                    Request.Invoke(c, null);
                    var health = c.GetComponent<Damageable>();
                    float before = health.Health;
                    health.TakeDamage(new DamageInfo(1f, c.transform.position, Vector3.zero, null, false));
                    if (health.Health >= before || c.IsAttacking)
                    { Fail("taking damage did not cancel the buffered attack"); return; }
                }
                else if (Observed.Count < Cases[scenario])
                {
                    for (int i=0;i<4;i++) Request.Invoke(c, null);
                }
                queued = true;
            }
        }
        catch (Exception ex) { Fail(ex.ToString()); }
    }

    static void Fail(string message)
    {
        Debug.LogError("COMBO QA FAIL " + message);
        SessionState.SetBool("WukongOpeningIntegrationCheck", false);
        EditorApplication.Exit(1);
    }
}








