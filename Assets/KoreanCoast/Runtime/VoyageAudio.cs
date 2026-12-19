using UnityEngine;

namespace KoreanCoast
{
    // The Resources prefab owns clip references and designer-adjustable cue timings.
    public sealed class VoyageAudio : MonoBehaviour
    {
        [Header("Music")]
        [SerializeField] AudioClip sailing, combat, harbor;
        [SerializeField, Min(.01f)] float musicFade = 1;
        [Header("Interface")]
        [SerializeField] AudioClip open, close, upgrade;
        [Header("Fishing and combat")]
        [SerializeField] AudioClip splash, catchFish, harpoon, damaged, sink, alert;
        [SerializeField, Min(0)] float catchSkip = .15f, harpoonSkip = .1f, alertSkip = .15f;
        [SerializeField, Min(0)] float damageCooldown = .3f, alertCooldown = 15;
        [Header("At sea")]
        [SerializeField] AudioClip engine, horn, rain, wind;
        [SerializeField, Min(.01f)] float engineFadeIn = .5f, engineFadeOut = 1;
        [SerializeField] Vector2 hornInterval = new Vector2(30, 70);
        [SerializeField] Vector2 hornPitch = new Vector2(.95f, 1.05f);
        [SerializeField, Min(0)] float windOn = 10, windOff = 8;
        [SerializeField, Min(1)] float audibleRange = 95;

        FishingOperation op;
        KoreanCoastBoatPlayer boat;
        KoreaVoyage voyage;
        IllegalFishingBoatSpawner fleet;
        AudioSource ui, sinking;
        Loop motor, rainfall, gusts, sailingMusic, combatMusic, harborMusic;
        readonly AudioSource[] shots = new AudioSource[8];
        readonly System.Random random = new System.Random();
        int nextShot;
        float hornRemaining, nextDamage, musicVolume = 1, effectsVolume = 1;
        bool windy, wasAtSea, previousPause;
        IllegalFishingBoat arrowTarget;

        public void Initialize(FishingOperation operation, KoreanCoastBoatPlayer player, KoreaVoyage owner, Camera camera)
        {
            op = operation;
            boat = player;
            voyage = owner;
            fleet = op.GetComponent<IllegalFishingBoatSpawner>();
            previousPause = AudioListener.pause;
            if (camera && camera.TryGetComponent(out AudioListener listener)) listener.enabled = false;
            if (!player.TryGetComponent(out AudioListener ears)) ears = player.gameObject.AddComponent<AudioListener>();
            ears.enabled = true;

            sailingMusic = new Loop(Source(sailing, true));
            combatMusic = new Loop(Source(combat, true));
            harborMusic = new Loop(Source(harbor, true));
            ui = Source(null, true);
            sinking = Source(sink, true);
            motor = new Loop(Source(engine));
            rainfall = new Loop(Source(rain));
            gusts = new Loop(Source(wind));
            for (int i = 0; i < shots.Length; i++)
            {
                var source = shots[i] = Source(null);
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 10;
                source.maxDistance = audibleRange;
                source.dopplerLevel = 0;
            }
            ResetTrip();
        }

        AudioSource Source(AudioClip clip, bool alwaysAudible = false)
        {
            var node = new GameObject(clip ? clip.name : "Effects");
            node.transform.SetParent(transform, false);
            var source = node.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = clip;
            source.ignoreListenerPause = alwaysAudible;
            return source;
        }

        public void SetVolumes(float music, float effects)
        {
            musicVolume = music;
            effectsVolume = effects;
            ui.volume = sinking.volume = effects;
            foreach (var shot in shots) shot.volume = effects;
        }

        public void Panel(bool opening) => ui.PlayOneShot(opening ? open : close);
        public void Upgrade() => ui.PlayOneShot(upgrade);
        public void Splash() => Play(splash, .1f);
        public void Caught() => Play(catchFish, catchSkip, duringPause: op.Screen == VoyageScreen.Harbor);
        public void Fire() => Play(harpoon, harpoonSkip);
        public void EnemySunk(Vector3 point) => Play(sink, position: point);
        public void PlayerSunk()
        {
            sinking.volume = effectsVolume;
            sinking.Play();
        }
        public void Damaged()
        {
            if (Time.time < nextDamage) return;
            nextDamage = Time.time + damageCooldown;
            Play(damaged, .5f);
        }

        public void EnemyArrow(IllegalFishingBoat target)
        {
            if (target == arrowTarget) return;
            arrowTarget = target;
            if (!target || Time.time < target.NextAlertTime) return;
            target.NextAlertTime = Time.time + alertCooldown;
            Play(alert, alertSkip);
        }

        void Play(AudioClip clip, float skip = 0, float pitch = 1, Vector3? position = null, bool duringPause = false)
        {
            var source = shots[nextShot];
            nextShot = (nextShot + 1) % shots.Length;
            source.Stop();
            source.ignoreListenerPause = duringPause;
            source.spatialBlend = position.HasValue ? 1 : 0;
            if (position.HasValue) source.transform.position = position.Value;
            source.clip = clip;
            source.pitch = pitch;
            source.time = Mathf.Clamp(skip, 0, clip.length - .001f);
            source.Play();
        }

        float Pick(Vector2 range) => Mathf.Lerp(range.x, range.y, (float)random.NextDouble());

        public void ResetTrip()
        {
            hornRemaining = Pick(hornInterval);
            nextDamage = 0;
            arrowTarget = null;
            sinking.Stop();
            StopSea();
        }

        void StopSea()
        {
            wasAtSea = windy = false;
            motor.Stop();
            rainfall.Stop();
            gusts.Stop();
            foreach (var shot in shots)
                if (!shot.ignoreListenerPause || op.Screen != VoyageScreen.Harbor) shot.Stop();
        }

        // Fade progress is independent of the user's channel volume.
        sealed class Loop
        {
            readonly AudioSource source;
            float level;

            public Loop(AudioSource source)
            {
                this.source = source;
                source.loop = true;
                source.volume = 0;
            }

            public void Fade(bool active, float volume, float seconds)
            {
                if (!active && level == 0) return;
                level = Mathf.MoveTowards(level, active ? 1 : 0, Time.unscaledDeltaTime / seconds);
                source.volume = level * volume;
                if (level == 0) source.Stop();
                else if (!source.isPlaying) source.Play();
            }

            public void Stop()
            {
                source.Stop();
                level = source.volume = 0;
            }
        }

        void LateUpdate()
        {
            bool atSea = op.Screen == VoyageScreen.Sailing && !op.Finished;
            bool battle = atSea && fleet && fleet.Engaged;
            AudioListener.pause = !atSea || op.OverlayOpen;
            sailingMusic.Fade(atSea && !battle, musicVolume, musicFade);
            combatMusic.Fade(battle, musicVolume, musicFade);
            harborMusic.Fade(op.Screen == VoyageScreen.Harbor, musicVolume, musicFade);
            if (!atSea)
            {
                if (wasAtSea) StopSea();
                return;
            }
            if (op.OverlayOpen) return;
            wasAtSea = true;
            bool moving = boat.CurrentSpeed > .1f;
            windy = voyage.WindSpeed >= (windy ? windOff : windOn);
            motor.Fade(moving, effectsVolume, moving ? engineFadeIn : engineFadeOut);
            rainfall.Fade(voyage.IsRaining, effectsVolume, 2);
            gusts.Fade(windy, effectsVolume, 2);
            if (moving) hornRemaining -= Time.deltaTime;
            if (moving && hornRemaining <= 0)
            {
                Play(horn, pitch: Pick(hornPitch));
                hornRemaining = Pick(hornInterval);
            }
        }

        void OnDestroy()
        {
            AudioListener.pause = previousPause;
        }
    }
}

