// A small stand-in for the parts of Unity that the driving code uses, so its tests run without Unity (see README.md).
// Same axes and conventions as Unity: left-handed, +Y up, +Z forward, Euler order z, x, y.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Vector2
    {
        public string ToString(string f) { var c = System.Globalization.CultureInfo.InvariantCulture; return $"({x.ToString(f, c)}, {y.ToString(f, c)})"; } public override string ToString() => ToString("F2");
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public float this[int i] { get => i == 0 ? x : y; set { if (i == 0) x = value; else y = value; } }
        public static Vector2 zero => default; public static Vector2 one => new Vector2(1, 1); public static Vector2 up => new Vector2(0, 1); public static Vector2 right => new Vector2(1, 0); public static Vector2 left => new Vector2(-1, 0); public static Vector2 down => new Vector2(0, -1);
        public float magnitude => MathF.Sqrt(x * x + y * y); public float sqrMagnitude => x * x + y * y;
        public Vector2 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : zero; } }
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator -(Vector2 a) => new Vector2(-a.x, -a.y);
        public static Vector2 operator *(Vector2 a, float k) => new Vector2(a.x * k, a.y * k);
        public static Vector2 operator *(float k, Vector2 a) => a * k;
        public static Vector2 operator /(Vector2 a, float k) => new Vector2(a.x / k, a.y / k); public static Vector2 operator *(Vector2 a, Vector2 b) => new Vector2(a.x * b.x, a.y * b.y);
        public static bool operator ==(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 9.99999944E-11f;
        public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);
        public override bool Equals(object o) => o is Vector2 v && v == this; public override int GetHashCode() => HashCode.Combine(x, y);
        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0); public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
        public static Vector2 Max(Vector2 a, Vector2 b) => new Vector2(MathF.Max(a.x, b.x), MathF.Max(a.y, b.y)); public static Vector2 ClampMagnitude(Vector2 v, float m) => v.sqrMagnitude > m * m ? v.normalized * m : v;
        public static Vector2 Min(Vector2 a, Vector2 b) => new Vector2(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y));
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static float Dot(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y; public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
    }

    public struct Vector3Int : IEquatable<Vector3Int>
    {
        public int x, y, z;
        public Vector3Int(int a, int b, int c) { x = a; y = b; z = c; }
        public static Vector3Int RoundToInt(Vector3 v) => new Vector3Int(Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.y), Mathf.RoundToInt(v.z));
        public static Vector3Int FloorToInt(Vector3 v) => new Vector3Int(Mathf.FloorToInt(v.x), Mathf.FloorToInt(v.y), Mathf.FloorToInt(v.z));
        public static Vector3Int operator +(Vector3Int a, Vector3Int b) => new Vector3Int(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3Int operator -(Vector3Int a, Vector3Int b) => new Vector3Int(a.x - b.x, a.y - b.y, a.z - b.z);
        public bool Equals(Vector3Int o) => x == o.x && y == o.y && z == o.z;
        public override bool Equals(object o) => o is Vector3Int v && Equals(v);
        public override int GetHashCode() => x * 73856093 ^ y * 19349663 ^ z * 83492791;
        public override string ToString() => $"({x}, {y}, {z})";
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) { this.x = x; this.y = y; z = 0f; }
        public static Vector3 zero => default; public static Vector3 one => new Vector3(1, 1, 1);
        public static Vector3 up => new Vector3(0, 1, 0); public static Vector3 down => new Vector3(0, -1, 0);
        public static Vector3 right => new Vector3(1, 0, 0); public static Vector3 left => new Vector3(-1, 0, 0);
        public static Vector3 forward => new Vector3(0, 0, 1); public static Vector3 back => new Vector3(0, 0, -1);
        public float sqrMagnitude => x * x + y * y + z * z; public float magnitude => MathF.Sqrt(x * x + y * y + z * z);
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : zero; } }
        public void Normalize() => this = normalized;
        public float this[int i] { get => i == 0 ? x : i == 1 ? y : z; set { if (i == 0) x = value; else if (i == 1) y = value; else z = value; } }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float k) => new Vector3(a.x * k, a.y * k, a.z * k);
        public static Vector3 operator *(float k, Vector3 a) => a * k;
        public static Vector3 operator /(Vector3 a, float k) => new Vector3(a.x / k, a.y / k, a.z / k);
        public static bool operator ==(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 9.99999944E-11f;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public override bool Equals(object o) => o is Vector3 v && v.x == x && v.y == y && v.z == z; public override int GetHashCode() => HashCode.Combine(x, y, z);
        public string ToString(string f) { var c = System.Globalization.CultureInfo.InvariantCulture; return $"({x.ToString(f, c)}, {y.ToString(f, c)}, {z.ToString(f, c)})"; } public override string ToString() => ToString("F2");
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
        public static Vector3 MoveTowards(Vector3 a, Vector3 b, float d) { Vector3 v = b - a; float m = v.magnitude; return m <= d || m == 0f ? b : a + v / m * d; }
        public static Vector3 Slerp(Vector3 a, Vector3 b, float t)
        {
            t = Mathf.Clamp01(t); float la = a.magnitude, lb = b.magnitude; if (la < 1e-6f || lb < 1e-6f) return Lerp(a, b, t);
            Vector3 u = a / la, w = b / lb; float dot = Mathf.Clamp(Dot(u, w), -1f, 1f), angle = MathF.Acos(dot); if (angle < 1e-4f) return Lerp(a, b, t);
            Vector3 side = (w - u * dot).normalized; if (side == zero) side = Cross(u, MathF.Abs(u.y) < 0.9f ? up : right).normalized;
            return (u * MathF.Cos(angle * t) + side * MathF.Sin(angle * t)) * Mathf.Lerp(la, lb, t);
        }
        public static Vector3 Project(Vector3 v, Vector3 n) { float s = n.sqrMagnitude; return s < 1e-12f ? zero : n * (Dot(v, n) / s); }
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) => v - Project(v, n);
        public static Vector3 ClampMagnitude(Vector3 v, float m) => v.sqrMagnitude > m * m ? v.normalized * m : v;
        public static float Angle(Vector3 a, Vector3 b) { float d = MathF.Sqrt(a.sqrMagnitude * b.sqrMagnitude); return d < 1e-15f ? 0f : MathF.Acos(Mathf.Clamp(Dot(a, b) / d, -1f, 1f)) * Mathf.Rad2Deg; }
        public static float SignedAngle(Vector3 a, Vector3 b, Vector3 axis) => Angle(a, b) * (Dot(axis, Cross(a, b)) >= 0f ? 1f : -1f);
        public static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(MathF.Min(a.x, b.x), MathF.Min(a.y, b.y), MathF.Min(a.z, b.z));
        public static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(MathF.Max(a.x, b.x), MathF.Max(a.y, b.y), MathF.Max(a.z, b.z));
        public static Vector3 SmoothDamp(Vector3 a, Vector3 b, ref Vector3 v, float time, float max = float.PositiveInfinity, float dt = 0.02f)
        { float o = 2f / MathF.Max(1e-4f, time), x = o * dt, e = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x); Vector3 c = a - b, t = (v + c * o) * dt; v = (v - t * o) * e; return b + (c + t) * e; }
    }

    public struct Vector4
    {
        public float x, y, z, w; public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public Vector4(float x, float y, float z) : this(x, y, z, 0f) { }
        public Vector4(float x, float y) : this(x, y, 0f, 0f) { }
        public static bool operator ==(Vector4 a, Vector4 b) => a.x == b.x && a.y == b.y && a.z == b.z && a.w == b.w; public static bool operator !=(Vector4 a, Vector4 b) => !(a == b); public override bool Equals(object o) => o is Vector4 v && v == this; public override int GetHashCode() => (x, y, z, w).GetHashCode();
        public float this[int i] { get => i == 0 ? x : i == 1 ? y : i == 2 ? z : w; set { if (i == 0) x = value; else if (i == 1) y = value; else if (i == 2) z = value; else w = value; } }
        public static Vector4 zero => default; public static Vector4 one => new Vector4(1, 1, 1, 1); public static implicit operator Vector4(Vector3 v) => new Vector4(v.x, v.y, v.z, 0); public static implicit operator Vector3(Vector4 v) => new Vector3(v.x, v.y, v.z);
    }
    public struct Vector2Int { public int x, y; public Vector2Int(int x, int y) { this.x = x; this.y = y; } }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z, a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v) { var u = new Vector3(q.x, q.y, q.z); Vector3 t = Vector3.Cross(u, v) * 2f; return v + t * q.w + Vector3.Cross(u, t); }
        public static bool operator ==(Quaternion a, Quaternion b) => Dot(a, b) > 0.999999f; public static bool operator !=(Quaternion a, Quaternion b) => !(a == b);
        public override bool Equals(object o) => o is Quaternion q && q == this; public override int GetHashCode() => HashCode.Combine(x, y, z, w);
        public static float Dot(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
        public Quaternion normalized { get { float m = MathF.Sqrt(Dot(this, this)); return m < 1e-9f ? identity : new Quaternion(x / m, y / m, z / m, w / m); } }
        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        public static Quaternion AngleAxis(float deg, Vector3 axis) { axis = axis.normalized; float h = deg * Mathf.Deg2Rad * 0.5f, s = MathF.Sin(h); return new Quaternion(axis.x * s, axis.y * s, axis.z * s, MathF.Cos(h)); }
        public static Quaternion Euler(float x, float y, float z) => AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, Vector3.forward);
        public static Quaternion Euler(Vector3 e) => Euler(e.x, e.y, e.z);
        public static float Angle(Quaternion a, Quaternion b) { float d = MathF.Min(MathF.Abs(Dot(a, b)), 1f); return d > 0.999999f ? 0f : MathF.Acos(d) * 2f * Mathf.Rad2Deg; }
        public static Quaternion LookRotation(Vector3 f) => LookRotation(f, Vector3.up);
        public static Quaternion LookRotation(Vector3 f, Vector3 up)
        {
            f = f.normalized; if (f == Vector3.zero) return identity; Vector3 r = Vector3.Cross(up, f); r = r.sqrMagnitude < 1e-12f ? (MathF.Abs(f.y) > 0.9f ? Vector3.right : Vector3.Cross(Vector3.up, f).normalized) : r.normalized; Vector3 u = Vector3.Cross(f, r);
            return FromAxes(r, u, f);
        }
        internal static Quaternion FromAxes(Vector3 r, Vector3 u, Vector3 f)
        {
            float m00 = r.x, m10 = r.y, m20 = r.z, m01 = u.x, m11 = u.y, m21 = u.z, m02 = f.x, m12 = f.y, m22 = f.z, t = m00 + m11 + m22; Quaternion q;
            if (t > 0f) { float s = MathF.Sqrt(t + 1f) * 2f; q = new Quaternion((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, 0.25f * s); }
            else if (m00 > m11 && m00 > m22) { float s = MathF.Sqrt(1f + m00 - m11 - m22) * 2f; q = new Quaternion(0.25f * s, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s); }
            else if (m11 > m22) { float s = MathF.Sqrt(1f + m11 - m00 - m22) * 2f; q = new Quaternion((m01 + m10) / s, 0.25f * s, (m12 + m21) / s, (m02 - m20) / s); }
            else { float s = MathF.Sqrt(1f + m22 - m00 - m11) * 2f; q = new Quaternion((m02 + m20) / s, (m12 + m21) / s, 0.25f * s, (m10 - m01) / s); }
            return q.normalized;
        }
        public static Quaternion FromToRotation(Vector3 a, Vector3 b) { a = a.normalized; b = b.normalized; float d = Vector3.Dot(a, b); if (d > 0.999999f) return identity; if (d < -0.999999f) return AngleAxis(180f, Vector3.Cross(a, MathF.Abs(a.x) < 0.9f ? Vector3.right : Vector3.up)); Vector3 c = Vector3.Cross(a, b); return new Quaternion(c.x, c.y, c.z, 1f + d).normalized; }
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
        {
            t = Mathf.Clamp01(t); float d = Dot(a, b); if (d < 0f) { b = new Quaternion(-b.x, -b.y, -b.z, -b.w); d = -d; }
            float p = 1f - t, q = t; if (d < 0.9995f) { float o = MathF.Acos(d), s = MathF.Sin(o); p = MathF.Sin((1f - t) * o) / s; q = MathF.Sin(t * o) / s; }
            return new Quaternion(a.x * p + b.x * q, a.y * p + b.y * q, a.z * p + b.z * q, a.w * p + b.w * q).normalized;
        }
        public static Quaternion Lerp(Quaternion a, Quaternion b, float t) => Slerp(a, b, t);
        public static Quaternion RotateTowards(Quaternion a, Quaternion b, float deg) { float n = Angle(a, b); return n < 1e-6f ? b : Slerp(a, b, MathF.Min(1f, deg / n)); }
        public void ToAngleAxis(out float deg, out Vector3 axis) { var q = normalized; float s = MathF.Sqrt(MathF.Max(0f, 1f - q.w * q.w)); deg = 2f * MathF.Acos(Mathf.Clamp(q.w, -1f, 1f)) * Mathf.Rad2Deg; axis = s < 1e-5f ? Vector3.right : new Vector3(q.x / s, q.y / s, q.z / s); }
        public Vector3 eulerAngles
        {
            get
            {
                Vector3 f = this * Vector3.forward, u = this * Vector3.up, r = this * Vector3.right; float ex = MathF.Asin(Mathf.Clamp(-f.y, -1f, 1f)), ey, ez;
                if (MathF.Abs(f.y) < 0.99999f) { ey = MathF.Atan2(f.x, f.z); ez = MathF.Atan2(r.y, u.y); } else { ey = MathF.Atan2(-r.z, r.x); ez = 0f; }
                float D(float v) { v *= Mathf.Rad2Deg; return v < 0f ? v + 360f : v; }
                return new Vector3(D(ex), D(ey), D(ez));
            }
        }
    }

    public struct Matrix4x4
    {
        public float m00, m10, m20, m30, m01, m11, m21, m31, m02, m12, m22, m32, m03, m13, m23, m33;
        public static Matrix4x4 identity => new Matrix4x4 { m00 = 1, m11 = 1, m22 = 1, m33 = 1 };
        public static Matrix4x4 TRS(Vector3 t, Quaternion q, Vector3 s) { Vector3 a = q * Vector3.right * s.x, b = q * Vector3.up * s.y, c = q * Vector3.forward * s.z; return new Matrix4x4 { m00 = a.x, m10 = a.y, m20 = a.z, m01 = b.x, m11 = b.y, m21 = b.z, m02 = c.x, m12 = c.y, m22 = c.z, m03 = t.x, m13 = t.y, m23 = t.z, m33 = 1 }; }
        public Vector3 MultiplyPoint3x4(Vector3 p) => new Vector3(m00 * p.x + m01 * p.y + m02 * p.z + m03, m10 * p.x + m11 * p.y + m12 * p.z + m13, m20 * p.x + m21 * p.y + m22 * p.z + m23);
        public Vector3 MultiplyPoint(Vector3 p) => MultiplyPoint3x4(p);
        public Vector3 MultiplyVector(Vector3 p) => new Vector3(m00 * p.x + m01 * p.y + m02 * p.z, m10 * p.x + m11 * p.y + m12 * p.z, m20 * p.x + m21 * p.y + m22 * p.z);
        public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b)
        {
            Vector3 c0 = a.MultiplyVector(new Vector3(b.m00, b.m10, b.m20)), c1 = a.MultiplyVector(new Vector3(b.m01, b.m11, b.m21)), c2 = a.MultiplyVector(new Vector3(b.m02, b.m12, b.m22)), t = a.MultiplyPoint3x4(new Vector3(b.m03, b.m13, b.m23));
            return new Matrix4x4 { m00 = c0.x, m10 = c0.y, m20 = c0.z, m01 = c1.x, m11 = c1.y, m21 = c1.z, m02 = c2.x, m12 = c2.y, m22 = c2.z, m03 = t.x, m13 = t.y, m23 = t.z, m33 = 1 };
        }
        public Matrix4x4 inverse
        {
            get
            {
                Vector3 a = new Vector3(m00, m10, m20), b = new Vector3(m01, m11, m21), c = new Vector3(m02, m12, m22); float det = Vector3.Dot(a, Vector3.Cross(b, c));
                Vector3 r0 = Vector3.Cross(b, c) / det, r1 = Vector3.Cross(c, a) / det, r2 = Vector3.Cross(a, b) / det, t = new Vector3(m03, m13, m23);
                return new Matrix4x4 { m00 = r0.x, m01 = r0.y, m02 = r0.z, m10 = r1.x, m11 = r1.y, m12 = r1.z, m20 = r2.x, m21 = r2.y, m22 = r2.z, m03 = -Vector3.Dot(r0, t), m13 = -Vector3.Dot(r1, t), m23 = -Vector3.Dot(r2, t), m33 = 1 };
            }
        }
    }

    public struct Color
    {
        public float r, g, b, a; public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1, 1, 1); public static Color black => new Color(0, 0, 0); public static Color clear => new Color(0, 0, 0, 0); public static Color red => new Color(1, 0, 0); public static Color blue => new Color(0, 0, 1);
        static bool Near(float a, float b) => Math.Abs(a - b) < 1e-5f; public static bool operator ==(Color a, Color b) => Near(a.r, b.r) && Near(a.g, b.g) && Near(a.b, b.b) && Near(a.a, b.a); public static bool operator !=(Color a, Color b) => !(a == b);
        static float Dark(float v) => v <= 0.0031308f ? 12.92f * v : 1.055f * MathF.Pow(v, 1f / 2.4f) - 0.055f; static float Bright(float v) => v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f);
        public Color gamma => new Color(Dark(r), Dark(g), Dark(b), a); public Color linear => new Color(Bright(r), Bright(g), Bright(b), a); public float maxColorComponent => MathF.Max(r, MathF.Max(g, b));
        public static Color operator *(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a * k); public static Color Lerp(Color a, Color b, float t) { t = Mathf.Clamp01(t); return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t); }
    }
    public struct Color32 { public byte r, g, b, a; public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; } public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f); public static implicit operator Color32(Color c) => new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(c.a) * 255f)); }
    public struct Rect { public float x, y, width, height; public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; } public static Rect MinMaxRect(float a, float b, float c, float d) => new Rect(a, b, c - a, d - b); public bool Overlaps(Rect o) => o.xMax > xMin && o.xMin < xMax && o.yMax > yMin && o.yMin < yMax; public float xMin => x; public float yMin => y; public float xMax => x + width; public float yMax => y + height; public Vector2 center => new Vector2(x + width * 0.5f, y + height * 0.5f); public Vector2 size => new Vector2(width, height); public Vector2 min => new Vector2(x, y); public static bool operator ==(Rect a, Rect b) => a.x == b.x && a.y == b.y && a.width == b.width && a.height == b.height; public static bool operator !=(Rect a, Rect b) => !(a == b); public override bool Equals(object o) => o is Rect r && r == this; public override int GetHashCode() => (x, y, width, height).GetHashCode(); public Vector2 max => new Vector2(x + width, y + height); public bool Contains(Vector2 p) => p.x >= x && p.y >= y && p.x < xMax && p.y < yMax; }
    public struct Ray { public Vector3 origin, direction; public Ray(Vector3 o, Vector3 d) { origin = o; direction = d; } }

    public struct Bounds
    {
    public float SqrDistance(Vector3 p) { Vector3 a = min, b = max; float x = Mathf.Max(a.x - p.x, 0f, p.x - b.x), y = Mathf.Max(a.y - p.y, 0f, p.y - b.y), z = Mathf.Max(a.z - p.z, 0f, p.z - b.z); return x * x + y * y + z * z; }
        public void Expand(float by) => size = size + Vector3.one * by;
        public Vector3 center, extents; public Bounds(Vector3 c, Vector3 size) { center = c; extents = size * 0.5f; }
        public Vector3 size { get => extents * 2f; set => extents = value * 0.5f; } public Vector3 min => center - extents; public Vector3 max => center + extents;
        public void Encapsulate(Vector3 p) { Vector3 a = Vector3.Min(min, p), b = Vector3.Max(max, p); center = (a + b) * 0.5f; extents = (b - a) * 0.5f; }
        public bool Contains(Vector3 p) { Vector3 d = p - center; return MathF.Abs(d.x) <= extents.x && MathF.Abs(d.y) <= extents.y && MathF.Abs(d.z) <= extents.z; }
    }

    public static class Mathf
    {
        public const float PI = MathF.PI, Deg2Rad = MathF.PI / 180f, Rad2Deg = 180f / MathF.PI, Infinity = float.PositiveInfinity, NegativeInfinity = float.NegativeInfinity, Epsilon = 1.4e-45f;
        public static float Sin(float v) => MathF.Sin(v); public static float Cos(float v) => MathF.Cos(v); public static float Tan(float v) => MathF.Tan(v); public static float Asin(float v) => MathF.Asin(v); public static float Acos(float v) => MathF.Acos(v);
        public static float Atan(float v) => MathF.Atan(v); public static float Atan2(float y, float x) => MathF.Atan2(y, x); public static float Sqrt(float v) => MathF.Sqrt(v); public static float Exp(float v) => MathF.Exp(v); public static float Log(float v) => MathF.Log(v); public static float Log(float v, float b) => MathF.Log(v, b); public static float Pow(float a, float b) => MathF.Pow(a, b);
        public static float Abs(float v) => MathF.Abs(v); public static int Abs(int v) => Math.Abs(v); public static float Sign(float v) => v >= 0f ? 1f : -1f;
        public static float Min(float a, float b) => a < b ? a : b; public static float Max(float a, float b) => a > b ? a : b; public static int Min(int a, int b) => Math.Min(a, b); public static int Max(int a, int b) => Math.Max(a, b);
        public static float Min(params float[] v) { float m = v[0]; foreach (float f in v) m = Min(m, f); return m; } public static float Max(params float[] v) { float m = v[0]; foreach (float f in v) m = Max(m, f); return m; }
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v; public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v; public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t); public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t; public static float InverseLerp(float a, float b, float v) => a != b ? Clamp01((v - a) / (b - a)) : 0f;
        public static float MoveTowards(float a, float b, float d) => Abs(b - a) <= d ? b : a + Sign(b - a) * d; public static float SmoothStep(float a, float b, float t) { t = Clamp01(t); t = t * t * (3f - 2f * t); return a + (b - a) * t; }
        public static float Floor(float v) => MathF.Floor(v); public static float Ceil(float v) => MathF.Ceiling(v); public static float Round(float v) => MathF.Round(v); public static int FloorToInt(float v) => (int)MathF.Floor(v); public static int CeilToInt(float v) => (int)MathF.Ceiling(v); public static int RoundToInt(float v) => (int)MathF.Round(v);
        public static float Repeat(float t, float l) => Clamp(t - Floor(t / l) * l, 0f, l); public static float PingPong(float t, float l) { t = Repeat(t, l * 2f); return l - Abs(t - l); }
        public static float DeltaAngle(float a, float b) { float d = Repeat(b - a, 360f); return d > 180f ? d - 360f : d; } public static float LerpAngle(float a, float b, float t) => a + DeltaAngle(a, b) * Clamp01(t); public static float MoveTowardsAngle(float a, float b, float d) { float e = DeltaAngle(a, b); return -d < e && e < d ? b : MoveTowards(a, a + e, d); }
        public static bool Approximately(float a, float b) => Abs(b - a) < Max(1e-6f * Max(Abs(a), Abs(b)), Epsilon * 8f);
        /// Exactly like Unity's, with the most speed.
        public static float SmoothDamp(float a, float b, ref float v, float time, float max = float.PositiveInfinity, float dt = 0.02f)
        {
            time = Max(1e-4f, time); float o = 2f / time, x = o * dt, e = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x), c = a - b, goal = b, most = max * time;
            c = Clamp(c, -most, most); b = a - c;
            float t = (v + o * c) * dt; v = (v - o * t) * e;
            float r = b + (c + t) * e;
            if (goal - a > 0f == r > goal) { r = goal; v = 0f; }
            return r;
        }
        static readonly int[] perm = MakePerm(); static int[] MakePerm() { var r = new System.Random(7); var p = new int[512]; for (int i = 0; i < 256; i++) p[i] = i; for (int i = 255; i > 0; i--) { int j = r.Next(i + 1); (p[i], p[j]) = (p[j], p[i]); } for (int i = 0; i < 256; i++) p[256 + i] = p[i]; return p; }
        public static float PerlinNoise(float x, float y)
        {
            int X = FloorToInt(x) & 255, Y = FloorToInt(y) & 255; x -= Floor(x); y -= Floor(y); float F(float t) => t * t * t * (t * (t * 6 - 15) + 10); float G(int h, float a, float b) { h &= 7; float u = h < 4 ? a : b, v = h < 4 ? b : a; return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v); }
            float u = F(x), v = F(y); int A = perm[X] + Y, B = perm[X + 1] + Y; float n = LerpUnclamped(LerpUnclamped(G(perm[A], x, y), G(perm[B], x - 1, y), u), LerpUnclamped(G(perm[A + 1], x, y - 1), G(perm[B + 1], x - 1, y - 1), u), v); return n * 0.5f + 0.5f;
        }
    }

    public struct Keyframe { public float time, value, inTangent, outTangent; public Keyframe(float t, float v) { time = t; value = v; inTangent = outTangent = 0f; } public Keyframe(float t, float v, float i, float o) { time = t; value = v; inTangent = i; outTangent = o; } }
    public class AnimationCurve
    {
        public Keyframe[] keys; public AnimationCurve(params Keyframe[] k) => keys = k;
        public static AnimationCurve Linear(float t0, float v0, float t1, float v1) { float s = (v1 - v0) / (t1 - t0); return new AnimationCurve(new Keyframe(t0, v0, s, s), new Keyframe(t1, v1, s, s)); }
        public int length => keys.Length;
        public float Evaluate(float t)
        {
            int n = keys.Length; if (n == 0) return 0f; if (t <= keys[0].time) return keys[0].value; if (t >= keys[n - 1].time) return keys[n - 1].value;
            int i = 0; while (t > keys[i + 1].time) i++; var a = keys[i]; var b = keys[i + 1]; float d = b.time - a.time, s = (t - a.time) / d, s2 = s * s, s3 = s2 * s;
            return (2 * s3 - 3 * s2 + 1) * a.value + (s3 - 2 * s2 + s) * d * a.outTangent + (-2 * s3 + 3 * s2) * b.value + (s3 - s2) * d * b.inTangent;
        }
    }
}
