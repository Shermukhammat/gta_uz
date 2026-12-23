#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// Starts the LifeTest scene: cars for the traffic, the player on foot or in a car, and the game camera.
public class LifeTestStart : MonoBehaviour
{
    public bool inCar;
    [Tooltip("0 = Bolta, 1 = Aziza")]
    public int hero;
    [Tooltip("Through the player's eyes, in the car and on foot.")]
    public bool firstPerson;
    public Material paint, dark;
    public List<CarSpec> realCars = new List<CarSpec>();      // used instead of the box cars when there are any
    public Vector3 start = new Vector3(-61f, 0.16f, 20f);
    public float yaw;

    void Start()
    {
        var store = new GameObject("BoxCarTemplates").transform;
        store.position = new Vector3(0f, -500f, 0f);
        var list = realCars.Count > 0 ? realCars : BoxCar.Catalog(store, paint, dark);
        if (TrafficManager.Instance) TrafficManager.Instance.catalog = list;
        var p = PlayerOnFoot.Instance;
        if (!p) return;
        if (Camera.main)
        {
            var c = Camera.main.GetComponent<ChaseCamera>();
            if (!c) { c = Camera.main.gameObject.AddComponent<ChaseCamera>(); c.remember = false; }
            p.chaseCamera = c;
            if (firstPerson) c.SetView(CameraView.Driver);
        }
        p.SetHero(hero);
        if (!inCar) { p.BeginOnFoot(start, yaw); if (firstPerson && p.chaseCamera && !p.chaseCamera.WalkInHead) p.chaseCamera.NextView(); return; }
        var car = Instantiate(list[0].prefab).GetComponent<ICar>();
        car.transform.gameObject.SetActive(true);
        car.Teleport(start, Quaternion.Euler(0f, yaw, 0f));
        car.Rig.SetPaint(list[0].paints[0]);
        p.BeginInCar(car);
    }
}
#endif
