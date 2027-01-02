// CATCH=<folder> WAY=arrest|free|seat|pull|owner|drags [WHO=bolta] [EVERY=0.25] ./sim.sh street CatchFilm
// Arrests and drivers who are torn out, with real people and the real Malibu 2, without pictures: writes film.json for Tools/pose/catch.py.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class CatchFilm : StreetBench
{
    static string N(float x) => x.ToString("0.#####", CultureInfo.InvariantCulture);
    static string M(Matrix4x4 m) => "[" + string.Join(",", new[] { m.m00, m.m01, m.m02, m.m03, m.m10, m.m11, m.m12, m.m13, m.m20, m.m21, m.m22, m.m23 }.Select(N)) + "]";
    static string Env(string k, string d) => Environment.GetEnvironmentVariable(k) is string s && s != "" ? s : d;

    readonly StringBuilder json = new StringBuilder("{\"frames\":["); int shots; float next, began, every; PoliceForce force; ICar car; string say = "";

    /// After everybody has moved his bones.
    [DefaultExecutionOrder(5000)] class Last : MonoBehaviour { public Action Does; void LateUpdate() => Does?.Invoke(); }

    void Shot()
    {
        if (began < 0f || Time.time - began < next - 0.01f) return; next += every;
        if (shots++ > 0) json.Append(",\n"); var p = car.Alive() ? CarDamage.Of(car)?.Pieces : null; var d = car.Alive() ? car.Rig.door : null;
        json.Append($"{{\"t\":{N(Time.time - began)},\"say\":\"{say}{(force && force.Custody.On ? " " + force.Custody.Now : "")}\",\"hero\":[{N(player.transform.position.x)},{N(player.transform.position.y)},{N(player.transform.position.z)}],\"yaw\":{N(player.transform.eulerAngles.y)},\"bar\":{N(Scuffle.On ? Scuffle.Bar : -1f)}");
        if (car.Alive()) json.Append($",\"car\":{M(car.transform.localToWorldMatrix)},\"back\":{N(p ? p.Angle(CarPart.WindL) : 0f)},\"front\":{N(car.Rig.DoorOpen)}");
        json.Append($",\"people\":[{string.Join(",", UnityEngine.Object.FindObjectsByType<Person>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(x => x.bones != null && x.seen && (x.transform.position - player.transform.position).sqrMagnitude < 200f).Select(x => $"{{\"who\":\"{x.who}\",\"bones\":[{string.Join(",", x.bones.Select(b => M(b.localToWorldMatrix)))}]}}"))}]");
        json.Append($",\"cuffs\":[{string.Join(",", UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(x => x.name == "Handcuff").Select(x => $"{{\"ring\":{(x.sharedMesh == HandcuffMesh.Ring ? 1 : 0)},\"m\":{M(x.transform.localToWorldMatrix)}}}"))}]}}");
    }

    Person Real(string who) { var p = Bones.Make(who); p.who = who; return p; }

    Officer Cop()
    {
        var p = Real(Env("COP", "m_office")); var b = p.gameObject.AddComponent<CharacterController>(); b.height = 1.76f; b.radius = 0.27f; b.center = new Vector3(0f, 0.9f, 0f); b.stepOffset = 0.32f; b.minMoveDistance = 0f;
        var o = p.gameObject.AddComponent<Officer>(); o.person = p; p.gameObject.SetActive(false); return o;
    }

    static CarSpec Malibu()
    {
        var s = UnityEngine.Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<CarSpec>("Assets/Data/Cars/malibu2.asset"));
        if (!s.prefab) s.prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cars/malibu2.prefab"); s.id = "malibu2";
        return s;
    }

    [UnityTest, Timeout(90000)]
    public IEnumerator Plays()
    {
        string folder = Environment.GetEnvironmentVariable("CATCH"), way = Env("WAY", "arrest"), who = Env("WHO", "bolta"), him = Env("HIM", "m_sport"); if (string.IsNullOrEmpty(folder)) Assert.Ignore("only for pictures");
        every = float.Parse(Env("EVERY", "0.25"), CultureInfo.InvariantCulture); began = -1f; Directory.CreateDirectory(folder); real = Real(who); var place = new Vector3(-30f, 0.05f, 55f); Assets.Doors = true;
        yield return Make(0, 0, place, before: () => { force = world.AddComponent<PoliceForce>(); force.carSpec = Malibu(); force.officer = Cop().gameObject; force.cuffs = new Material(Shader.Find("Universal Render Pipeline/Lit")); Health.Restore(); Wanted.Set(0); HotPlates.Forget(); });
        traffic.parked = 0; world.AddComponent<Last>().Does = Shot; crowd.prefabs = new[] { Real(him) }; crowd.prefabs[0].gameObject.SetActive(false); Toast.Show = s => Debug.Log("toast: " + s);
        if (way is "arrest" or "free")
        {
            var c = force.Park(place + new Vector3(5f, 0.05f, 7f), Vector3.forward); car = c.car; if (!c.GetComponent<CarDamage>()) c.gameObject.AddComponent<CarDamage>(); yield return Wait(1f); var o = force.Post(Cop(), place + new Vector3(-0.5f, 0f, -3.5f), null); o.home = c; Wanted.Set(1); began = Time.time;
            if (way == "free") { yield return Until(() => force.Custody.Now == Custody.Stage.Hold, 6f, "held"); GameInput.Scripted = () => { if (Time.frameCount % 5 == 0) GameInput.Touch.resist = true; }; yield return Until(() => !force.Custody.On, 6f, "free"); yield return Wait(4f); }
            else { yield return Until(() => force.Custody.Now == Custody.Stage.Done, 60f, "the end"); }
        }
        else if (way is "seat" or "owner")
        {
            var s = Malibu(); car = UnityEngine.Object.Instantiate(s.prefab).GetComponent<ICar>(); car.transform.gameObject.SetActive(true); car.Simulated = true; car.Teleport(place + Vector3.up * 0.05f, Quaternion.identity); player.BeginInCar(car); yield return Wait(1f); force.Post(Cop(), place + new Vector3(-4f, 0f, -3.5f), null); Wanted.Set(1); began = Time.time;
            yield return Until(() => force.Custody.Cuffed, 30f, "handcuffed"); yield return Wait(1f);
        }
        else
        {
            bool strong = way == "drags"; int look = 0; while (!(OwnerRules.Of(look, 1.35f) == OwnerRules.Way.Fights && !OwnerRules.Quick(look) && (strong ? Might.Of(look, false, 1.35f) > 1.24f : Might.Of(look, false, 1.35f) < 0.9f))) look++;
            var s = Malibu(); car = UnityEngine.Object.Instantiate(s.prefab).GetComponent<ICar>(); car.transform.gameObject.SetActive(true); car.Simulated = true; int lane = Game.Roads.NearestLane(place, 40f, out float at); Game.Roads.lanes[lane].Sample(at, out var mid, out var dir); car.Teleport(mid + Vector3.up * 0.05f, Quaternion.LookRotation(dir)); yield return Wait(1f);
            traffic.Adopt(car); CarPapers.Of(car).Unlock(); Assert.IsTrue(traffic.DriveOn(car, look)); for (float t = 0f; t < 1.5f; t += Time.deltaTime) { traffic.HoldStill(car); yield return null; }
            Vector3 door = CarEntry.HandlePlace(car) - car.transform.right * 1f; player.BeginOnFoot(door, car.transform.eulerAngles.y + 90f); for (float t = 0f; t < 0.6f; t += Time.deltaTime) { traffic.HoldStill(car); yield return null; }
            began = Time.time; yield return Press(() => GameInput.Touch.enterExit = true); if (!strong) GameInput.Scripted = () => { if (Time.frameCount % 7 == 0) GameInput.Touch.resist = true; };
            yield return Wait(way == "pull" ? 12f : 10f);
        }
        began = -1f; GameInput.Scripted = null; json.Append("]}"); File.WriteAllText(folder + "/film.json", json.ToString()); Wanted.Set(0); Health.Restore(); Toast.Show = null; Debug.Log($"film {way}: {shots} pictures");
    }
}
