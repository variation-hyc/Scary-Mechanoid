using System;
using System.Collections.Generic;
using UnityEngine;
using RimWorld;
using Verse;
using Verse.Sound;
using Verse.AI;

namespace ScaryMech
{
    // 1. 确保这里的字段名和 XML 里的 defName 完全一致
    [DefOf]
    public static class ScaryDefOf
    {
        public static ThoughtDef ScaredBaby;
        public static HediffDef ScaredByMech;
    }

    public class PawnRenderNodeShifter : PawnRenderNode_AnimalPart
    {
        public PawnRenderNodeShifter(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree) 
            : base(pawn, props, tree)
        {
        }

        public override Graphic GraphicFor(Pawn pawn)
        {
            var comp = pawn.GetComp<CompIntimidator>();

            if (comp != null && comp.IsIntimidating)
            {
                comp.EnsureScaryGraphicLoaded();
                if (comp.CachedScaryMat != null)
                {
                    return comp.CachedScaryMat;
                }
            }

            return base.GraphicFor(pawn);
        }
    }
    
    public class CompIntimidator : ThingComp
    {
        public CompPropertiesIntimidator Props => (CompPropertiesIntimidator)this.props;
        public bool IsIntimidating = false;
        
        public Graphic CachedScaryMat = null;
        private Texture2D _cachedUIIcon = null;
        private Sustainer _scarySoundSustainer;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            
            // 恐吓贴图与 UI 图标都改为懒加载，避免加载存档时的异步线程访问 Unity 资源
            // UI 图标改为懒加载，避免在异步加载线程里访问 Unity 资源
        }

        public override void CompTick()
        {
            base.CompTick();
            
            // 3. 修正：声音逻辑重写
            // 不要在这里写 if (!IsIntimidating) return; 否则无法停止声音
            
            if (this.IsIntimidating && this.parent.Spawned)
            {
                // A. 维持声音
                if (_scarySoundSustainer == null || _scarySoundSustainer.Ended)
                {
                    // 只有当声音定义了且支持 sustain 时才创建
                    if (Props.ScarySound != null && Props.ScarySound.sustain)
                    {
                        SoundInfo info = SoundInfo.InMap(this.parent, MaintenanceType.PerTick);
                        _scarySoundSustainer = Props.ScarySound.TrySpawnSustainer(info);
                    }
                }
                // 每一帧都必须调用 Maintain
                _scarySoundSustainer?.Maintain();

                // B. 执行恐吓逻辑 (每 N tick 执行一次)
                // 增加 HashOffset 防止所有机器人在同一帧计算，减少卡顿
                if (this.parent.IsHashIntervalTick(Props.EffectInterval > 0 ? Props.EffectInterval : 60))
                {
                    DoScaryLogic();
                }
            }
            else
            {
                // C. 停止声音 (当模式关闭 或 机器人消失时)
                if (_scarySoundSustainer != null && !_scarySoundSustainer.Ended)
                {
                    _scarySoundSustainer.End();
                    _scarySoundSustainer = null;
                }
            }
        }

        public void EnsureScaryGraphicLoaded()
        {
            if (CachedScaryMat != null || string.IsNullOrEmpty(Props.ScaryGraphicsPath))
            {
                return;
            }

            Vector2 drawSize = Vector2.one;
            if (this.parent is Pawn pawn)
            {
                PawnKindLifeStage lifeStage = pawn.ageTracker?.CurKindLifeStage;
                if (lifeStage?.bodyGraphicData != null)
                {
                    drawSize = lifeStage.bodyGraphicData.drawSize;
                }
                else if (pawn.kindDef?.lifeStages != null && pawn.kindDef.lifeStages.Count > 0 &&
                         pawn.kindDef.lifeStages[0].bodyGraphicData != null)
                {
                    drawSize = pawn.kindDef.lifeStages[0].bodyGraphicData.drawSize;
                }
                else if (this.parent.def.graphicData != null)
                {
                    drawSize = this.parent.def.graphicData.drawSize;
                }
            }
            else if (this.parent.def.graphicData != null)
            {
                drawSize = this.parent.def.graphicData.drawSize;
            }

            CachedScaryMat = GraphicDatabase.Get<Graphic_Multi>(
                Props.ScaryGraphicsPath,
                ShaderDatabase.Cutout,
                drawSize,
                Color.white
            );
        }

        private void DoScaryLogic()
        {
            float radius = Props.ScareRadius;
            Map map = this.parent.Map;
            if (map == null) return;

            // 优化：只获取附近的 Pawn，而不是全图遍历 (如果地图人很多，全图遍历很慢)
            // 但 RimWorld API 通常只能遍历 mapPawns.AllHumanlikeSpawned
            // 这里保持原样即可，除非你需要极致优化
            List<Pawn> pawns = map.mapPawns.AllPawns;
            
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn target = pawns[i];
                if (target.RaceProps == null || !target.RaceProps.Humanlike) continue;
                // 必须是新生儿/婴儿/儿童
                if (!(target.DevelopmentalStage.Juvenile() || target.DevelopmentalStage.Newborn())) continue;
                if (target.MapHeld != map) continue;
                IntVec3 targetPos = target.Spawned ? target.Position : target.PositionHeld;
                if (!targetPos.IsValid) continue;
                // 距离判断 (平方距离比开根号快)
                if (targetPos.DistanceToSquared(this.parent.Position) > radius * radius) continue;
                // 视线判断 (昂贵操作，放在最后)
                if (!GenSight.LineOfSight(this.parent.Position, targetPos, map)) continue;
                
                ApplyScareEffect(target);
            }
        }

        private void ApplyScareEffect(Pawn victim)
        {
            if (victim.Dead) return;
            if (victim.Downed && !(victim.DevelopmentalStage.Baby() || victim.DevelopmentalStage.Newborn())) return;
            
            ApplyScareMood(victim);
            ApplyScareHediff(victim);
            
            if (victim.Faction == Faction.OfPlayer)
            {
                if (victim.DevelopmentalStage.Newborn())
                {
                    TryCrying(victim);
                    return;
                }

                TryRunning(victim);
            }
            else
            {
                TryCrying(victim);
            }
        }

        private void ApplyScareMood(Pawn victim)
        {
            if (victim.needs?.mood == null) return;
            
            // 4. 修正：直接使用 DefOf，不要用 GetNamed
            if (ScaryDefOf.ScaredBaby != null)
            {
                victim.needs.mood.thoughts.memories.TryGainMemory(ScaryDefOf.ScaredBaby);
            }
        }
        
        private void ApplyScareHediff(Pawn victim)
        {
            // 4. 修正：直接使用 DefOf
            if (ScaryDefOf.ScaredByMech != null)
            {
                victim.health.AddHediff(ScaryDefOf.ScaredByMech);
            }
        }
        
        private void TryRunning(Pawn victim)
        {
            IntVec3 fleeDest = CellFinderLoose.GetFleeDest(victim, new List<Thing> { this.parent }, 23f);
            
            if (fleeDest.IsValid) 
            {
                Job job = JobMaker.MakeJob(JobDefOf.FleeAndCower, fleeDest, this.parent);
                victim.jobs.TryTakeOrderedJob(job, JobTag.Escaping);
                // MoteMaker.ThrowText(victim.DrawPos, victim.Map, "Run away!", Color.white);
            }
            else
            {
                TryCrying(victim);
            }
        }

        private void TryCrying(Pawn victim)
        {
            // 尝试获取 Crying 状态，如果没有定义则回退到 Wander_Psychotic
            MentalStateDef stateToApply = DefDatabase<MentalStateDef>.GetNamed("Crying", false) 
                                          ?? MentalStateDefOf.Wander_Psychotic;

            if (!victim.InMentalState)
            {
                victim.mindState.mentalStateHandler.TryStartMentalState(
                    stateToApply,
                    "ScaredByMech".Translate(),
                    true
                );
                
                string text = (stateToApply.defName == "Crying") ? "Waaaaah!" : "Scared Stiff";
                MoteMaker.ThrowText(victim.DrawPos, victim.Map, text, Color.red);
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref IsIntimidating, "isIntimidating");
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
            {
                yield return g;
            }

            if (this.parent is Pawn pawn && this.parent.Faction == Faction.OfPlayer)
            {
                if (_cachedUIIcon == null && !string.IsNullOrEmpty(Props.uiIconPath))
                {
                    _cachedUIIcon = ContentFinder<Texture2D>.Get(Props.uiIconPath);
                }

                yield return new Command_Toggle
                {
                    defaultLabel = "恐吓模式",
                    defaultDesc = "开启后，机械体发出骇人笑声并恐吓附近的幼儿",
                    icon = _cachedUIIcon ?? TexCommand.Attack,
                    isActive = () => this.IsIntimidating, 
                    toggleAction = () => 
                    {
                        this.IsIntimidating = !this.IsIntimidating;
                        pawn.Drawer.renderer.SetAllGraphicsDirty();
                        
                        // Gizmo 里不需要处理声音的 Start/End，
                        // 全部交给 CompTick 里的状态机处理，这样最稳健。
                        
                        if (this.IsIntimidating)
                        {
                            Log.Message("[ScaryMech] 恐吓模式已开启！"); 
                        }
                    }
                };
            }
        }
        
        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            _scarySoundSustainer?.End();
            _scarySoundSustainer = null;
        }
    }
}
