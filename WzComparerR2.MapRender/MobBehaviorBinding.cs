using System;
using System.Collections.Generic;
using WzComparerR2.Animation;
using WzComparerR2.MapRender.Patches2;
using WzComparerR2.PluginBase;

namespace WzComparerR2.MapRender
{
    public delegate Music.Handle SoundEffectPlayer(params string[] paths);

    public class MobBehaviorBinding
    {
        public MobBehaviorBinding(LifeItem life, SoundEffectPlayer playSoundEff, Dictionary<int, Music.Handle> sharedMobSoundHandles, Action<BehaviorController> trySummonMob, Action<LifeItem, int, int> requestMoveLayer, Action<SceneItem> requestRemoveFromLayer, IDictionary<string, MobProjectileItem.Definition> projectiles, Action<BehaviorController, MobProjectileItem.Definition, TimeSpan> spawnProjectile, MapRenderTimer timer)
        {
            this.life = life;
            this.animator = life.View.Animator as StateMachineAnimator;
            this.controller = life.Controller;
            this.playSoundEff = playSoundEff;
            this.sharedMobSoundHandles = sharedMobSoundHandles;
            this.soundPath = $@"Sound\Mob.img\{life.ID:D7}";
            this.trySummonMob = trySummonMob;
            this.requestMoveLayer = requestMoveLayer;
            this.requestRemoveFromLayer = requestRemoveFromLayer;
            this.projectiles = projectiles;
            this.spawnProjectile = spawnProjectile;
            this.timer = timer;
        }

        private readonly LifeItem life;
        private readonly StateMachineAnimator animator;
        private readonly BehaviorController controller;
        private readonly SoundEffectPlayer playSoundEff;
        private readonly string soundPath;
        private readonly Dictionary<int, Music.Handle> sharedMobSoundHandles;
        private readonly Dictionary<string, string> soundPaths = new Dictionary<string, string>();
        private readonly Action<BehaviorController> trySummonMob;
        private readonly Action<LifeItem, int, int> requestMoveLayer;
        private readonly Action<SceneItem> requestRemoveFromLayer;

        private readonly IDictionary<string, MobProjectileItem.Definition> projectiles;
        private readonly Action<BehaviorController, MobProjectileItem.Definition, TimeSpan> spawnProjectile;
        private readonly MapRenderTimer timer;
        private MapRenderTimer.Handle projectileTimer;

        public void Bind()
        {
            if (this.animator == null || this.controller == null)
            {
                return;
            }

            this.soundPaths.Clear();
            var soundNode = PluginManager.FindWz(this.soundPath);
            if (soundNode != null)
            {
                foreach (var node in soundNode.Nodes)
                {
                    this.soundPaths[node.Text] = this.soundPath + "\\" + node.Text;
                }
            }

            this.controller.SetAnimationList(this.animator.Data.States);

            this.controller.MobHit += (o, e) =>
            {
                string aniName = Prefer("hit1", "hit");
                if (aniName == null)
                {
                    this.controller.RecoverHit();
                    return;
                }
                SetAni(aniName);
                PlayMobSound("Damage", "Hit", "Hit1", "Hit2", "Hit3");
            };

            this.controller.StateChanged += (o, e) =>
            {
                var bState = e.BState;
                var hState = e.HState;
                var vState = e.VState;
                var pState = e.PState;
                string aniName;
                string defaultMoveAni = pState == BehaviorController.ProvokeState.Chase ? "chase" : "move";

                switch (bState)
                {
                    case BehaviorController.BaseState.Idle: // goto check VState if Idle else return
                        break;

                    case BehaviorController.BaseState.Regen:
                        aniName = Prefer("regen");
                        if (aniName == null)
                        {
                            this.controller.EndRegen();
                            return;
                        }
                        if (SetIfDifferent(aniName) && this.controller.PlayRegenSound)
                        {
                            PlayMobSound("Regen", "Regen1");
                        }
                        return;

                    case BehaviorController.BaseState.Hit:
                        aniName = Prefer("hit1", "hit");
                        if (aniName == null)
                        {
                            this.controller.RecoverHit();
                            return;
                        }
                        SetIfDifferent(aniName);
                        return;

                    case BehaviorController.BaseState.Died:
                        if (e.StateType == BehaviorController.StateType.Base)
                        {
                            this.timer.Unregister(this.projectileTimer);
                            this.projectileTimer = null;
                        }
                        aniName = Prefer("die1", "die");
                        if (aniName == null)
                        {
                            this.trySummonMob(this.controller);
                            if (this.controller.NoRegen)
                            {
                                this.requestRemoveFromLayer(this.controller.Owner);
                                break;
                            }
                            this.controller.RecoverDied();
                            return;
                        }
                        if (SetIfDifferent(aniName) && this.controller.PlayDieSound)
                        {
                            PlayMobSound("Die", "Die0", "Die1", "Die2", "DieF");
                        }
                        return;

                    case BehaviorController.BaseState.Attack:
                        var selectedAttack = this.controller.SelectedAttack;
                        aniName = Prefer(selectedAttack);
                        if (aniName == null)
                        {
                            this.controller.EndAttack();
                            return;
                        }
                        if (SetIfDifferent(aniName))
                        {
                            if (this.projectiles.TryGetValue(aniName, out var projectile))
                            {
                                if (projectile.AttackAfter <= 0)
                                {
                                    this.spawnProjectile(this.controller, projectile, TimeSpan.Zero);
                                }
                                else
                                {
                                    this.projectileTimer = this.timer.Register(TimeSpan.FromMilliseconds(projectile.AttackAfter), elapsed =>
                                    {
                                        this.projectileTimer = null;
                                        this.spawnProjectile(this.controller, projectile, elapsed);
                                    }, removeOnMapChange: true);
                                }
                            }
                            if (selectedAttack == "attack1")
                            {
                                PlayMobSound("Attack1", "Attack");
                            }
                            else if (selectedAttack.Contains("attack"))
                            {
                                PlayMobSound(selectedAttack.Replace("attack", "Attack"));
                            }
                            else if (selectedAttack == "skill1")
                            {
                                PlayMobSound("Skill1", "Skill");
                            }
                            else if (this.controller.SelectedAttack.Contains("skill"))
                            {
                                PlayMobSound(selectedAttack.Replace("skill", "Skill"));
                            }
                        }
                        SetEffectIfDifferent(aniName + "_effect");
                        return;

                    default:
                        goto case BehaviorController.BaseState.Idle;
                }

                switch (vState)
                {
                    case BehaviorController.VerticalState.Fly:
                        SetIfDifferent(Prefer("fly"));
                        break;

                    case BehaviorController.VerticalState.Jump:
                    case BehaviorController.VerticalState.Fall:
                        SetIfDifferent(Prefer("jump", "fly", "stand", "move"));
                        break;

                    case BehaviorController.VerticalState.Stop:
                        if (hState == BehaviorController.HorizontalState.MoveL || hState == BehaviorController.HorizontalState.MoveR)
                        {
                            SetIfDifferent(Prefer(defaultMoveAni, "fly"));
                            if (e.StateType == BehaviorController.StateType.Horizontal && (BehaviorController.HorizontalState)e.PrevState == BehaviorController.HorizontalState.Stop)
                            {
                                PlayMobSound(true, "Move");
                            }
                        }
                        else
                        {
                            aniName = Prefer("stand", "fly");
                            if (SetIfDifferent(aniName) && aniName == "stand")
                            {
                                this.PlayMobSound(true, "Stand");
                            }
                        }
                        break;

                    default:
                        goto case BehaviorController.VerticalState.Stop;
                }
            };

            this.controller.LayerChanged += (o, e) =>
            {
                var prevLayer = e.PrevLayer;
                var newLayer = e.NewLayer;
                this.requestMoveLayer(this.controller.Owner, prevLayer, newLayer);
            };

            this.animator.AnimationEnd += (o, e) =>
            {
                switch (e.CurrentState)
                {
                    case "regen":
                        this.controller.EndRegen();
                        break;

                    case "stand":
                        e.NextState = e.CurrentState;
                        PlayMobSound(true, "Stand");
                        break;

                    case "fly":
                    case "jump":
                    case "chase":
                        e.NextState = e.CurrentState;
                        break;

                    case "move":
                        e.NextState = e.CurrentState;
                        PlayMobSound(true, "Move");
                        break;

                    case "hit1":
                    case "hit":
                        this.controller.RecoverHit();
                        break;

                    case "die1":
                    case "die":
                        this.trySummonMob(this.controller);
                        if (this.controller.NoRegen)
                        {
                            this.requestRemoveFromLayer(this.controller.Owner);
                            break;
                        }
                        this.controller.RecoverDied();
                        break;

                    case string s when s.StartsWith("attack") || s.StartsWith("skill") || s.StartsWith("pattern"):
                        this.controller.EndAttack();
                        break;

                    default:
                        goto case "regen";
                }
            };

            this.animator.EffectAnimationEnd += (o, e) =>
            {
                switch (e.CurrentState)
                {
                    case string s when s.Contains("effect"):
                        e.NextState = "invisible";
                        break;

                    default:
                        break;
                }
            };
        }

        private void PlayMobSound(params string[] candidates)
        {
            PlayMobSound(false, candidates);
        }

        private void PlayMobSound(bool skipIfPlaying, params string[] candidates)
        {
            if (skipIfPlaying && this.sharedMobSoundHandles.TryGetValue(this.life.ID, out var previous))
            {
                if (previous.IsActive)
                {
                    return;
                }
                this.sharedMobSoundHandles.Remove(this.life.ID);
            }

            foreach (var candidate in candidates)
            {
                if (this.soundPaths.TryGetValue(candidate, out var path))
                {
                    var playback = this.playSoundEff(path);
                    if (skipIfPlaying && playback != null)
                    {
                        this.sharedMobSoundHandles[this.life.ID] = playback;
                    }
                    return;
                }
            }
        }

        private string Prefer(params string[] names)
        {
            foreach (var n in names)
            {
                if (this.animator.Data.States.Contains(n))
                {
                    return n;
                }
            }
            return null;
        }

        private bool SetAni(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }
            this.animator.SetAnimation(name);
            return true;
        }

        private bool SetIfDifferent(string name)
        {
            if (string.IsNullOrEmpty(name) || this.animator.GetCurrent() == name)
            {
                return false;
            }
            this.animator.SetAnimation(name);
            return true;
        }

        private bool SetEffectIfDifferent(string name)
        {
            if (string.IsNullOrEmpty(name) || this.animator.GetCurrentEffect() == name)
            {
                return false;
            }
            this.animator.SetEffectAnimation(name);
            return true;
        }
    }
}
