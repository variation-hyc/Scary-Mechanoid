using System.Collections.Generic;
using UnityEngine;
using Verse;
using RimWorld;

namespace ScaryMech
{
    public class ScaryMechSettings : ModSettings
    {
        public const int DefaultSoundVolume = 30;
        public const int DefaultAttackDamage = 1;
        public const int DefaultMoodPenalty = 10;

        public int SoundVolume = DefaultSoundVolume;
        public int AttackDamage = DefaultAttackDamage;
        public int MoodPenalty = DefaultMoodPenalty;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref SoundVolume, "soundVolume", DefaultSoundVolume);
            Scribe_Values.Look(ref AttackDamage, "attackDamage", DefaultAttackDamage);
            Scribe_Values.Look(ref MoodPenalty, "moodPenalty", DefaultMoodPenalty);
            base.ExposeData();
        }
    }

    public class ScaryMechMod : Mod
    {
        public static ScaryMechSettings Settings;
        private static bool _defaultsCached;
        private static List<FloatRange> _soundVolumeDefaults;
        private static List<float> _toolPowerDefaults;
        private static float _moodPenaltyDefault;

        public ScaryMechMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<ScaryMechSettings>();
            LongEventHandler.ExecuteWhenFinished(ApplySettings);
        }

        public override string SettingsCategory()
        {
            return "ScaryMech";
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(inRect);

            listing.Label("ScaryMech.Settings.SoundVolume".Translate(Settings.SoundVolume));
            float sound = listing.Slider(Settings.SoundVolume, 0f, 60f);
            int newSound = Mathf.RoundToInt(sound);
            if (newSound != Settings.SoundVolume)
            {
                Settings.SoundVolume = newSound;
                ApplySettings();
            }

            listing.Gap(6f);

            listing.Label("ScaryMech.Settings.AttackDamage".Translate(Settings.AttackDamage));
            float damage = listing.Slider(Settings.AttackDamage, 1f, 100f);
            int newDamage = Mathf.RoundToInt(damage);
            if (newDamage != Settings.AttackDamage)
            {
                Settings.AttackDamage = newDamage;
                ApplySettings();
            }

            listing.Gap(6f);

            listing.Label("ScaryMech.Settings.MoodPenalty".Translate(Settings.MoodPenalty));
            float mood = listing.Slider(Settings.MoodPenalty, 1f, 100f);
            int newMood = Mathf.RoundToInt(mood);
            if (newMood != Settings.MoodPenalty)
            {
                Settings.MoodPenalty = newMood;
                ApplySettings();
            }

            listing.End();
        }

        public override void WriteSettings()
        {
            base.WriteSettings();
            ApplySettings();
        }

        public static void ApplySettings()
        {
            if (Settings == null) return;

            CacheDefaultsIfNeeded();

            SoundDef soundDef = DefDatabase<SoundDef>.GetNamed("ScarySound", false);
            if (soundDef?.subSounds != null)
            {
                float volume = Mathf.Clamp(Settings.SoundVolume, 0, 60);
                for (int i = 0; i < soundDef.subSounds.Count; i++)
                {
                    if (Settings.SoundVolume == ScaryMechSettings.DefaultSoundVolume &&
                        _soundVolumeDefaults != null && i < _soundVolumeDefaults.Count)
                    {
                        soundDef.subSounds[i].volumeRange = _soundVolumeDefaults[i];
                    }
                    else
                    {
                        soundDef.subSounds[i].volumeRange = new FloatRange(volume, volume);
                    }
                }
            }

            ThingDef mechDef = DefDatabase<ThingDef>.GetNamed("Mech_Intimidator", false);
            if (mechDef?.tools != null)
            {
                float power = Mathf.Clamp(Settings.AttackDamage, 1, 100);
                for (int i = 0; i < mechDef.tools.Count; i++)
                {
                    if (Settings.AttackDamage == ScaryMechSettings.DefaultAttackDamage &&
                        _toolPowerDefaults != null && i < _toolPowerDefaults.Count)
                    {
                        mechDef.tools[i].power = _toolPowerDefaults[i];
                    }
                    else
                    {
                        mechDef.tools[i].power = power;
                    }
                }
            }

            ThoughtDef thoughtDef = DefDatabase<ThoughtDef>.GetNamed("ScaredBaby", false);
            if (thoughtDef?.stages != null && thoughtDef.stages.Count > 0)
            {
                float penalty = Mathf.Clamp(Settings.MoodPenalty, 1, 100);
                if (Settings.MoodPenalty == ScaryMechSettings.DefaultMoodPenalty)
                {
                    thoughtDef.stages[0].baseMoodEffect = _moodPenaltyDefault;
                }
                else
                {
                    thoughtDef.stages[0].baseMoodEffect = -penalty;
                }
            }
        }

        private static void CacheDefaultsIfNeeded()
        {
            if (_defaultsCached) return;

            SoundDef soundDef = DefDatabase<SoundDef>.GetNamed("ScarySound", false);
            if (soundDef?.subSounds != null)
            {
                _soundVolumeDefaults = new List<FloatRange>(soundDef.subSounds.Count);
                for (int i = 0; i < soundDef.subSounds.Count; i++)
                {
                    _soundVolumeDefaults.Add(soundDef.subSounds[i].volumeRange);
                }
            }

            ThingDef mechDef = DefDatabase<ThingDef>.GetNamed("Mech_Intimidator", false);
            if (mechDef?.tools != null)
            {
                _toolPowerDefaults = new List<float>(mechDef.tools.Count);
                for (int i = 0; i < mechDef.tools.Count; i++)
                {
                    _toolPowerDefaults.Add(mechDef.tools[i].power);
                }
            }

            ThoughtDef thoughtDef = DefDatabase<ThoughtDef>.GetNamed("ScaredBaby", false);
            if (thoughtDef?.stages != null && thoughtDef.stages.Count > 0)
            {
                _moodPenaltyDefault = thoughtDef.stages[0].baseMoodEffect;
            }

            _defaultsCached = true;
        }
    }
}
