// see https://aka.ms/new-console-template for more information
using System;
using Verse;
using Verse.AI;
using Verse.Sound;
using RimWorld;
using UnityEngine;

namespace ScaryMech
{
    public class CompPropertiesIntimidator : CompProperties
    {
        public float ScareRadius = 14.0f;
        public string ScaryGraphicsPath;
        public string uiIconPath;
        public SoundDef ScarySound;
        public int EffectInterval = 60;

        public CompPropertiesIntimidator()
        {
            this.compClass = typeof(CompIntimidator); 
        }
    }
}