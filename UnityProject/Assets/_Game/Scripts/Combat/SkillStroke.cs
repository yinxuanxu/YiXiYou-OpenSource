using UnityEngine;

namespace Zaomeng
{
    // World-space billboards retain the painted silhouette when the camera moves.
    public sealed class SkillStroke : MonoBehaviour
    {
        public enum Paint { Flame, Nimbus, Crescent, FireBlade }
        static readonly SkillStroke[] emitters = new SkillStroke[4];
        ParticleSystem particles;
        Material brush;

        static SkillStroke Emitter(Paint paint)
        {
            int slot = (int)paint;
            if (emitters[slot]) return emitters[slot];
            var go = new GameObject("Skill paint " + paint);
            var fx = go.AddComponent<SkillStroke>();
            fx.particles = go.AddComponent<ParticleSystem>();
            fx.particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = fx.particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 192;
            main.startSpeed = 0;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = fx.particles.emission;
            emission.enabled = false;
            var shape = fx.particles.shape;
            shape.enabled = false;
            var color = fx.particles.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(.88f,0),new GradientAlphaKey(1,.18f),new GradientAlphaKey(.85f,.55f),new GradientAlphaKey(0,1)});
            color.color = gradient;
            var scale = fx.particles.sizeOverLifetime;
            scale.enabled = true;
            scale.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
                new Keyframe(0,.72f), new Keyframe(.25f,1), new Keyframe(.65f,1.04f), new Keyframe(1,.65f)));
            fx.brush = new Material(Shader.Find("Sprites/Default")) {
                mainTexture = Resources.Load<Texture2D>("SkillPaint/" + paint)
            };
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = fx.brush;
            renderer.maxParticleSize = 1;
            fx.particles.Play();
            return emitters[slot] = fx;
        }

        public static void Dab(Paint paint, Vector3 pos, Vector3 velocity, float size, float life, float angle = 0)
        {
            Emitter(paint).particles.Emit(new ParticleSystem.EmitParams {
                position = pos, velocity = velocity, startSize = size, startLifetime = life,
                rotation = angle, startColor = Color.white
            }, 1);
        }

        public static void FireWheel(Vector3 center, float radius, int beat)
        {
            for (int i=0; i<10; i++)
            {
                float angle = (i/10f + beat*.048f)*Mathf.PI*2;
                Vector3 radial = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Vector3 tangent = Vector3.Cross(Vector3.up,radial);
                Dab(Paint.Flame, center+radial*radius*.66f, tangent*4+Vector3.up*.95f,
                    1.05f+(i%3)*.16f,.32f,Mathf.Sin(angle)*34);
            }
        }

        void OnDestroy() { if (brush) Destroy(brush); }
    }
}
