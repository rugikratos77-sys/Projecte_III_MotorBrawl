using MotorBrawl.Visuals;
using UnityEngine;
using UnityEngine.Rendering;

namespace MotorBrawl.Scrap
{
    /// <summary>One-shot systems. The eight gate warnings have reserved slots even during a chain explosion.</summary>
    public sealed class ScrapFxPool : MonoBehaviour
    {
        private ParticleSystem[] _sparks, _orbs, _gates;
        private int _nextSpark, _nextOrb, _nextGate;

        public static ScrapFxPool Create(Transform parent)
        {
            var root = new GameObject("Scrap FX");
            root.transform.SetParent(parent, false);
            var pool = root.AddComponent<ScrapFxPool>();
            var spark = CartoonParticleMaterials.GetSparkBurstMaterial("Scrap", Color.white);
            var orb = CartoonParticleMaterials.GetSoftOrbMaterial("Scrap", Color.white, true);
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .65f), new GradientAlphaKey(0, 1) });

            pool._sparks = pool.Warm("Impact", 24, 24, spark, fade);
            pool._orbs = pool.Warm("Burst", 16, 32, orb, fade);
            pool._gates = pool.Warm("Gate", 8, 48, orb, fade);
            return pool;
        }

        private ParticleSystem[] Warm(string label, int count, int limit, Material paint, Gradient fade)
        {
            var systems = new ParticleSystem[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject(label + " " + i);
                go.transform.SetParent(transform, false);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = .08f;
                main.maxParticles = limit;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                var emission = ps.emission;
                emission.enabled = false;
                var shape = ps.shape;
                shape.enabled = false;
                var tint = ps.colorOverLifetime;
                tint.enabled = true;
                tint.color = new ParticleSystem.MinMaxGradient(fade);
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = paint;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                systems[i] = ps;
            }
            return systems;
        }

        private static ParticleSystem Take(ParticleSystem[] slots, ref int next, Vector3 pos)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                ParticleSystem ps = slots[next];
                next = (next + 1) % slots.Length;
                if (ps.IsAlive(false)) continue;
                ps.transform.position = pos;
                ps.Play(false);
                return ps;
            }
            return null;
        }

        private static void Burst(ParticleSystem ps, Vector3 pos, Color color, int count, float speed, float size, float life)
        {
            if (ps == null) return;
            var particle = new ParticleSystem.EmitParams { position = pos };
            for (int i = 0; i < count; i++)
            {
                // A golden-angle fan gives even coverage without touching gameplay's random stream.
                float angle = 2.399963f * i;
                float t = (i + 1f) / count;
                particle.velocity = new Vector3(Mathf.Cos(angle), .18f + (i % 5) * .19f, Mathf.Sin(angle))
                    * (speed * (.33f + .67f * t));
                particle.startLifetime = life * (1f - .4f * t);
                particle.startSize = size * (1.3f - .6f * t);
                particle.startColor = i % 4 == 0 ? Color.Lerp(color, Color.white, .65f) : color;
                ps.Emit(particle, 1);
            }
        }

        private static void Ring(ParticleSystem ps, Vector3 pos, Color color, int count, float radius, float speed, float life)
        {
            if (ps == null) return;
            var particle = new ParticleSystem.EmitParams { startColor = color, startLifetime = life };
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2f * Mathf.PI / count;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                particle.position = pos + radius * radial;
                particle.velocity = radial * speed;
                particle.startSize = i % 4 == 0 ? 1.65f : 1.05f;
                ps.Emit(particle, 1);
            }
        }

        public void PlayImpactSparks(Vector3 pos, Color color)
        {
            Burst(Take(_sparks, ref _nextSpark, pos), pos, color, 10, 7f, .84f, .39f);
        }

        public void PlayEnemyExplosion(Vector3 pos, float scale = 1f)
        {
            Burst(Take(_orbs, ref _nextOrb, pos), pos, CartoonUITheme.HotOrange, 18, 5f * scale, 2.4f * scale, .61f);
            Burst(Take(_sparks, ref _nextSpark, pos), pos, CartoonUITheme.SunGold, 16, 9f * scale, 1.1f * scale, .48f);
        }

        public void PlayKamikazeBlast(Vector3 pos)
        {
            Ring(Take(_orbs, ref _nextOrb, pos), pos, CartoonUITheme.HotCrimson, 32, .8f, 6.4f, .56f);
            PlayEnemyExplosion(pos, 1.6f);
        }

        public void PlayScrapCollect(Vector3 pos)
        {
            Burst(Take(_sparks, ref _nextSpark, pos), pos, CartoonUITheme.SunGold, 8, 4f, 1f, .44f);
        }

        public void PlayRepairPulse(Vector3 pos)
        {
            Ring(Take(_orbs, ref _nextOrb, pos), pos, CartoonUITheme.Emerald, 28, .9f, 4f, .74f);
            Burst(Take(_sparks, ref _nextSpark, pos), pos, CartoonUITheme.Emerald, 12, 4f, 1.26f, .69f);
        }

        /// <summary>
        /// F-229: Celebratory emerald-and-gold firework bursts & double pulse rings around the Reactor on Wave Clear!
        /// </summary>
        public void PlayWaveClearedCelebration(Vector3 center)
        {
            Vector3 ringOrigin = center + Vector3.up * 1.1f;
            Ring(Take(_orbs, ref _nextOrb, ringOrigin), ringOrigin, CartoonUITheme.SunGold, 32, 1.4f, 9.5f, .88f);
            Ring(Take(_orbs, ref _nextOrb, ringOrigin), ringOrigin, CartoonUITheme.Emerald, 28, 1.0f, 6.2f, .78f);

            Color[] colors = { CartoonUITheme.SunGold, CartoonUITheme.Emerald, CartoonUITheme.ArcadeBlue, CartoonUITheme.HotOrange };
            for (int i = 0; i < 4; i++)
            {
                float rad = (i * 90f + 45f) * Mathf.Deg2Rad;
                Vector3 burstPos = center + new Vector3(Mathf.Cos(rad) * 6.5f, 3.6f, Mathf.Sin(rad) * 6.5f);
                Burst(Take(_sparks, ref _nextSpark, burstPos), burstPos, colors[i], 20, 11.5f, 1.35f, .72f);
                Burst(Take(_orbs, ref _nextOrb, burstPos), burstPos, colors[(i + 1) & 3], 12, 6.5f, 1.85f, .66f);
            }
        }

        public void PlaySpawnGateWarning(Vector3 pos, float duration = 1.2f)
        {
            if (duration <= 0) return;
            pos.y += .22f;
            ParticleSystem gate = Take(_gates, ref _nextGate, pos);
            if (gate == null) return;
            Ring(gate, pos, CartoonUITheme.HotCrimson, 40, 2.35f, -.55f / duration, duration);
            var beacon = new ParticleSystem.EmitParams
            {
                startLifetime = duration, startSize = 1.75f, startColor = CartoonUITheme.HotOrange,
                velocity = Vector3.up * (.65f / duration)
            };
            for (int i = 0; i < 6; i++)
            {
                beacon.position = pos + Vector3.up * (i * .5f);
                gate.Emit(beacon, 1);
            }
        }

        private void OnDestroy()
        {
            // The systems die with their parent. Their shared materials/textures belong to CartoonParticleMaterials.
            _sparks = _orbs = _gates = null;
        }
    }
}
