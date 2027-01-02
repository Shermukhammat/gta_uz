// The people of the game with their real bones and moves, out of the text files of the project, without their skin: hands and poses can be measured,
// and Tools/pose draws what came out. Blending from one move to the next is not copied.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

public enum PersonAction : byte { Idle, Move, LookAround, WaitBus, Phone, Chat, Wave, Fall, FallBack, GetUp, GetUpBack, Dodge, Sit, GetIn, GetOut, Jump, Land }

/// A person. Without a skeleton (made with AddComponent) he only remembers what he does.
[DefaultExecutionOrder(-1000)]
public class Person : MonoBehaviour
{
    public Transform head, model; public Transform[] armL, armR; public float scale = 1f, height = 1.75f, pace = 1.3f, walkSpeed = 1.35f, seatHip = 0.46f, share = 1f; public CapsuleCollider capsule; public bool child, female; public Animator animator; public Renderer[] renderers = new Renderer[0]; public Vector3 eye = new Vector3(0f, 1.62f, 0.1f);
    public Vector3 EyeNow() => head ? head.position + head.rotation * (new Vector3(0f, 0.075f, 0.085f) * scale) : transform.TransformPoint(eye); public float StepPhase => Action == PersonAction.Move ? Mathf.Repeat(clock, 1f) : 0f;
    public PersonAction Action { get; private set; } public string who; public Transform[] bones;
    public float clock; float rate = 1f, shown;       // as in the real one: he slows down over several pictures
    public bool seen = true; public void SetLook(int i) { } public void SetVisible(bool on) => seen = on; public bool Visible => seen; public bool HeadShown { get; private set; } = true; public void ShowHead(bool on) => HeadShown = on;
    public void Do(PersonAction a, float fade = 0.2f, float startAt = 0f) { Action = a; clock = startAt; rate = 1f; }
    public void Walk(float speed, float dt)
    {
        shown = Mathf.Lerp(shown, speed / Mathf.Max(0.3f, scale), 1f - Mathf.Exp(-12f * dt)); float v = shown; bool moving = Mathf.Abs(v) > (Action == PersonAction.Move ? 0.12f : 0.25f);
        if (moving && Action != PersonAction.Move) Do(PersonAction.Move); else if (!moving && Action != PersonAction.Idle) Do(PersonAction.Idle);
        rate = moving ? v / walkSpeed : 1f;
    }
    public void Halt() { shown = 0f; if (Action == PersonAction.Move) Do(PersonAction.Idle); }
    void LateUpdate() { if (model is null) return; clock += Time.deltaTime * rate; Bones.Pose(this); }
}

public static class Bones
{
    static string A => Application.dataPath + "/";
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    static float[] Nums(string line) => Regex.Matches(line, @"[xyzw]: ([-+0-9.eE]+)").Select(m => F(m.Groups[1].Value)).ToArray();
    static string One(string d, string p) { var m = Regex.Match(d, p); return m.Success ? m.Groups[1].Value : null; }
    static readonly Dictionary<string, string[]> texts = new Dictionary<string, string[]>();

    /// One of the prefabs in People/Prefabs, standing at the origin.
    public static Person Make(string who)
    {
        if (!texts.TryGetValue(who, out var docs)) texts[who] = docs = Regex.Split(File.ReadAllText(A + $"People/Prefabs/{who}.prefab"), @"^--- ", RegexOptions.Multiline).Skip(1).ToArray();
        var tr = new Dictionary<long, Transform>(); var go = new Dictionary<long, GameObject>(); var father = new Dictionary<long, long>(); Transform top = null;
        foreach (var d in docs) if (d.StartsWith("!u!1 ")) go[long.Parse(One(d, @"&(-?\d+)"))] = new GameObject(One(d, @"m_Name: (.*)").Trim());
        foreach (var d in docs) if (d.StartsWith("!u!4 ")) { long id = long.Parse(One(d, @"&(-?\d+)")); tr[id] = go[long.Parse(One(d, @"m_GameObject: \{fileID: (-?\d+)"))].transform; father[id] = long.Parse(One(d, @"m_Father: \{fileID: (-?\d+)")); }
        foreach (var k in father) if (tr.TryGetValue(k.Value, out var f)) tr[k.Key].SetParent(f, false); else top = tr[k.Key];
        foreach (var d in docs) if (d.StartsWith("!u!4 ")) { var t = tr[long.Parse(One(d, @"&(-?\d+)"))]; var q = Nums(One(d, @"m_LocalRotation: (.*)")); var p = Nums(One(d, @"m_LocalPosition: (.*)")); var s = Nums(One(d, @"m_LocalScale: (.*)")); t.localScale = new Vector3(s[0], s[1], s[2]); t.localRotation = new Quaternion(q[0], q[1], q[2], q[3]); t.localPosition = new Vector3(p[0], p[1], p[2]); }
        var me = docs.First(x => x.StartsWith("!u!114 ") && x.Contains("headHidden:") && x.Contains("seatHip:")); var skin = docs.First(x => x.StartsWith("!u!137 "));
        Transform Ref(string n) => tr.TryGetValue(long.Parse(One(me, n + @": \{fileID: (-?\d+)")), out var t) ? t : null;
        Transform[] Refs(string from, string n) => Regex.Matches(One(from, n + @":\s*\n((?:  - .*\n)+)"), @"fileID: (-?\d+)").Select(m => tr[long.Parse(m.Groups[1].Value)]).ToArray();
        float Num(string n) => F(One(me, @"\n  " + n + @": ([-+0-9.eE]+)"));
        var b = top.gameObject.AddComponent<Person>(); b.name = b.who = who; b.head = Ref("head"); b.armL = Refs(me, "armL"); b.armR = Refs(me, "armR"); b.scale = Num("scale"); b.height = Num("height"); b.pace = Num("pace"); b.walkSpeed = Num("walkSpeed"); b.seatHip = Num("seatHip");
        b.model = top.Find("Model"); b.bones = Refs(skin, "m_Bones"); return b;
    }

    class Clip { public Dictionary<string, List<(float t, float[] v)>> rot = new Dictionary<string, List<(float, float[])>>(), pos = new Dictionary<string, List<(float, float[])>>(); public float length; }
    static readonly Dictionary<string, Clip> clips = new Dictionary<string, Clip>();

    static Clip Load(string name)
    {
        if (clips.TryGetValue(name, out var c)) return c;
        clips[name] = c = new Clip(); var into = c.rot; var keys = new List<(float, float[])>(); float time = 0f; bool on = false;
        foreach (var l in File.ReadLines(A + $"People/Animations/{name}.anim"))
        {
            if (l.StartsWith("  m_RotationCurves:")) { into = c.rot; on = true; } else if (l.StartsWith("  m_PositionCurves:")) { into = c.pos; on = true; } else if (l.StartsWith("  m_") && !l.StartsWith("  m_Pos") && !l.StartsWith("  m_Rot")) on = false;
            if (!on) continue; string s = l.Trim();
            if (s.StartsWith("time: ")) time = F(s.Substring(6)); else if (s.StartsWith("value: ")) keys.Add((time, Nums(s))); else if (s.StartsWith("path: ")) { into[s.Substring(6)] = keys; keys = new List<(float, float[])>(); }
        }
        c.length = c.rot.Values.Max(k => k[k.Count - 1].t); return c;
    }

    static float[] At(List<(float t, float[] v)> k, float t)
    {
        int i = 0; while (i + 1 < k.Count && k[i + 1].t <= t) i++;
        if (i + 1 >= k.Count) return k[k.Count - 1].v; float u = Math.Clamp((t - k[i].t) / (k[i + 1].t - k[i].t), 0f, 1f); var a = k[i].v; var b = k[i + 1].v; float turn = a.Length == 4 && a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3] < 0f ? -1f : 1f;
        return a.Zip(b, (x, y) => x + (y * turn - x) * u).ToArray();
    }

    /// Puts the bones where his move has them now.
    public static void Pose(Person p)
    {
        string name = p.Action == PersonAction.Move ? "Walk" : p.Action.ToString(); var c = Load(name); bool once = p.Action == PersonAction.GetIn || p.Action == PersonAction.GetOut || p.Action == PersonAction.Jump || p.Action == PersonAction.Land;
        float t = once ? Mathf.Min(p.clock, c.length) : Mathf.Repeat(p.clock, c.length);
        Transform Find(string path) { var r = p.model; foreach (var n in path.Split('/')) { r = r.Find(n); if (r is null) return null; } return r; }
        foreach (var k in c.rot) { var b = Find(k.Key); if (b is null) continue; var v = At(k.Value, t); b.localRotation = new Quaternion(v[0], v[1], v[2], v[3]).normalized; }
        foreach (var k in c.pos) { var b = Find(k.Key); if (b is null) continue; var v = At(k.Value, t); b.localPosition = new Vector3(v[0], v[1], v[2]); }
    }
}
