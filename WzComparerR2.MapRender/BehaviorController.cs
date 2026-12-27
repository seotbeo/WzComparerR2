using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WzComparerR2.MapRender.Patches2;

namespace WzComparerR2.MapRender
{
    public class BehaviorController
    {
        public BehaviorController(LifeItem life, FootholdManager fhManager, bool movementEnabled, bool summoned = false, bool playRegenMotion = true)
        {
            this.MovementEnabled = movementEnabled;
            this.Summoned = summoned;
            this.PlayRegenMotion = playRegenMotion;
            this.bState = BaseState.None;
            this.hState = HorizontalState.Stop;
            this.vState = VerticalState.Stop;
            this.pState = ProvokeState.None;
            this.fState = FlyingState.Start;

            this.Owner = life;
            this.ID = life.ID;

            this.FHManager = fhManager;

            this.x = life.X;
            this.y = life.Y;
            this.rx0 = life.Rx0;
            this.rx1 = life.Rx1;
            this.cy = life.Cy;
            this.basePos = new Vector2(this.x, this.cy);
            this.relPos = Vector2.Zero;
            this.baseFlipX = life.Flip;
            this._flipX = this.baseFlipX;
            this.availableArea = this.FHManager.Area;

            InitCurFoothold(this.basePos);
            InitMoveXLimit();
            this.baseFootholdGroup = this.curFootholdGroupID;
            this.baseFoothold = this.curFootholdID;
            this.baseMinMoveX = this.minMovePosX;
            this.baseMaxMoveX = this.maxMovePosX;

            this.curLayer = FHManager.GetLayerByFoothold(this.curFoothold);
            this.curLayerFoothold = this.curFoothold;
        }

        #region Consts
        private const int Walk_Force = 1400;
        private const int Walk_Drag = 800;
        private const float Slip_Force = 600.0f;
        private const int Slip_SpeedBase = 120;
        private const float Slip_SlopeThreshold = 0.9f;
        private const int SpeedBase = 125;
        private const int Fly_SpeedBase = 200;
        private const int Fly_Force = 1200;
        private const int Max_FallSpeed = 670;
        private const int JumpSpeed = 555;
        private const int GravityAcc = 2000;
        private const float RandomJumpProb = 0.003f;
        private const int JumpTriggerDistanceRange = 7;
        private const int MaxDownJumpHeight = 75;
        private const int DamageBase = 70;
        private const int DamageRange = 50;
        private const float RandomRestTimeBase = 2.5f;
        private const float RandomRestTimeRange = 2f;
        private const int PosGuardMargin = 500;
        private const int MoveXLimitMargin = 20;
        private const int MaxMoveSteps = 64;
        private const float CollisionTimeTolerance = 0.00001f;
        private const float WallContactTolerance = 0.0001f;
        private const int KnockbackSpeed = 125;
        #endregion

        #region Inner States
        private InitState inited = InitState.None;
        private BaseState bState;
        private HorizontalState hState;
        private VerticalState vState;
        private ProvokeState pState;

        private bool deceleratingToStop;
        private float hSpeed = 0;
        private float vSpeed = 0;
        private float? downJumpStartY;
        private FootholdItem downJumpStartFoothold;
        private FootholdItem fallStartFoothold;
        private FootholdItem lastCollidedVerticalWall;
        private float jumpStartX;
        private int jumpStartIndex; // 0: 기록 없음, 1: X1 출발, 2: X2 출발
        private int hp = 100;

        private int knockbackDir = 0;

        private TimeSpan restTime;

        private int curLayer = -1;
        private int curFootholdGroupID = -1;
        private FootholdItem curLayerFoothold;
        private FootholdItem curFoothold;
        private Vector2 relPos;

        private int attackIdx = -1;
        private int attackType = -1;

        private FlyingState fState;
        private Vector2 fly_TargetPos;
        private FootholdItem fly_TargetFoothold;
        private bool finishFlyX;
        private bool finishFlyY;
        private int fly_ToTargetDirX;
        private int fly_ToTargetDirY;

        private bool HasMoveTarget; // 이동 목표까지 상태 결정 차단
        private bool _flipX;
        private bool baseMoveXLimitAdjusted;
        #endregion

        private ReadOnlyCollection<string> aniList;
        private ReadOnlyCollection<string> attackList;
        private ReadOnlyCollection<string> skillList;
        private ReadOnlyCollection<string> patternList;

        private readonly TimeSpan MaxFrameTime = TimeSpan.FromMilliseconds(33);
        private readonly FootholdManager FHManager;
        private readonly HashSet<int> visitedFootholds = new HashSet<int>();
        private IRandom Random;

        private readonly int baseFoothold;
        private readonly int baseFootholdGroup;

        private readonly int x;
        private readonly int y;
        private readonly int cy;
        private readonly int? rx0;
        private readonly int? rx1;
        private readonly Rectangle availableArea;

        private Vector2 basePos;
        private bool baseFlipX;

        private readonly int baseMinMoveX;
        private readonly int baseMaxMoveX;
        private int minMovePosX;
        private int maxMovePosX;

        private int speed;
        private int flySpeed;
        private int chaseSpeed;
        private float slipSpeed;

        private bool noFlip;

        private bool hasMoveMotion;
        private bool hasJumpMotion;
        private bool hasFlyMotion;
        private bool hasChaseMotion;
        private bool hasAttackMotion;
        private bool hasSkillMotion;
        private bool hasPatternMotion;

        private int finalSpeed => this.flying ? this.flySpeed : (this.chasing ? this.chaseSpeed : this.speed);
        private float jumpTriggerDistance => Math.Abs(this.hSpeed) * 0.28f;
        private bool isRegenMotion => this.bState == BaseState.Regen;
        private bool isHitMotion => this.bState == BaseState.Hit;
        private bool isDieMotion => this.bState == BaseState.Died;
        private bool isAttackMotion => this.bState == BaseState.Attack;
        private bool grounded => this.vState == VerticalState.Stop;
        private bool flying => this.vState == VerticalState.Fly;
        private bool flyingToTarget => this.fly_TargetFoothold != null;
        private bool floating => this.vState == VerticalState.Jump || this.vState == VerticalState.Fall;
        private bool jumping => this.vState == VerticalState.Jump;
        private bool falling => this.vState == VerticalState.Fall;
        private bool chasing => this.pState == ProvokeState.Chase;
        private int curFootholdID => this.curFoothold?.ID ?? -1;
        private int curLayerFootholdID => this.curLayerFoothold?.ID ?? -1;

        public LifeItem Owner { get; }
        public int ID { get; }
        public bool NoRegen => this.Summoned;
        public bool Summoned { get; }
        public bool PlayRegenMotion { get; }
        public bool PlayRegenSound { get; set; } = true;
        public bool PlayDieSound { get; set; } = true;
        public bool FlipX => this.noFlip ? false : (this.MovementEnabled && !this.Fixed ? this._flipX : this.baseFlipX);
        public bool MovementEnabled { get; private set; }
        public bool DownJumpEnabled { get; set; } = false;
        public bool SwimEnabled { get; set; }
        public bool Fixed { get; set; }
        public bool BlockRevive { get; set; }
        public bool CanMove => this.hasMoveMotion;
        public bool CanJump => this.hasJumpMotion && this.bState == BaseState.Idle;
        public bool CanFly => this.hasFlyMotion;
        public bool CanChase => this.hasChaseMotion;
        public bool CanAttack => (this.hasAttackMotion || this.hasSkillMotion || this.hasPatternMotion) && this.bState == BaseState.Idle;
        public bool CanHit => this.bState == BaseState.Idle || this.bState == BaseState.Hit;
        public bool CanDie => this.bState != BaseState.Died;
        public int CurFoothold => this.curFootholdID;
        public int CurLayerFoothold => this.curLayerFootholdID;
        public Vector2 RelPos => relPos;
        public Vector2 CurPos => basePos + relPos;
        public Vector2 IntRelPos => new Vector2((int)relPos.X, (int)relPos.Y);
        public Vector2 IntCurPos => basePos + IntRelPos;
        public BaseState BState => this.bState;
        public HorizontalState HState => this.hState;
        public VerticalState VState => this.vState;
        public ProvokeState PState => this.pState;
        public string SelectedAttack
        {
            get
            {
                switch (attackType)
                {
                    case 0:
                        if (this.attackIdx >= 0 && this.attackIdx < this.attackList.Count)
                        {
                            return this.attackList[attackIdx];
                        }
                        break;

                    case 1:
                        if (this.attackIdx >= 0 && this.attackIdx < this.skillList.Count)
                        {
                            return this.skillList[attackIdx];
                        }
                        break;

                    case 2:
                        if (this.attackIdx >= 0 && this.attackIdx < this.patternList.Count)
                        {
                            return this.patternList[attackIdx];
                        }
                        break;
                }
                return string.Empty;
            }
        }

        public void InitRandom(IRandom random)
        {
            this.Random = random;
            this.inited |= InitState.Random;
        }

        public void SetAnimationList(ReadOnlyCollection<string> ani)
        {
            this.aniList = ani;
            this.hasMoveMotion = aniList.Contains("move");
            this.hasJumpMotion = aniList.Contains("jump");
            this.hasFlyMotion = aniList.Contains("fly");
            this.hasChaseMotion = aniList.Contains("chase");
            this.attackList = aniList.Where(a => a.StartsWith("attack")).ToList().AsReadOnly();
            this.skillList = aniList.Where(a => a.StartsWith("skill")).ToList().AsReadOnly();
            this.patternList = aniList.Where(a => a.StartsWith("pattern")).ToList().AsReadOnly();
            this.hasPatternMotion = patternList.Count > 0;
            this.hasAttackMotion = attackList.Count > 0;
            this.hasSkillMotion = skillList.Count > 0;
            this.inited |= InitState.AnimationList;
        }

        public void SetLifeInfo(LifeInfo info)
        {
            this.noFlip = info.noFlip;
            this.speed = Math.Min((int)(SpeedBase * (100f + info.speed) / 100f), 300);
            this.slipSpeed = Math.Min((int)(Slip_SpeedBase * (100f + info.speed) / 100f), 300);
            this.flySpeed = (int)(Fly_SpeedBase * (100f + info.flySpeed) / 100f);
            this.chaseSpeed = Math.Min((int)(SpeedBase * (100f + info.chaseSpeed) / 100f), 300);
            this.inited |= InitState.LifeInfo;
        }

        public void InitFlyState()
        {
            if (this.CanFly)
            {
                this.basePos.Y = this.y;
                SetHorizontalState(HorizontalState.MoveL);
                SetVerticalState(VerticalState.Fly);
                if (this.Summoned)
                {
                    if (this.rx0 == null)
                    {
                        this.minMovePosX = this.availableArea.Left;
                    }
                    if (this.rx1 == null)
                    {
                        this.maxMovePosX = this.availableArea.Right;
                    }
                }
                else // fly 몹은 맵 전체 이동 가능
                {
                    this.minMovePosX = this.availableArea.Left;
                    this.maxMovePosX = this.availableArea.Right;
                }
            }
            this.inited |= InitState.FlyState;
        }

        public void Reset()
        {
            SetBaseState(BaseState.Regen);
            if (this.flying)
            {
                SetHorizontalState(this.baseFlipX ? HorizontalState.MoveR : HorizontalState.MoveL);
                SetVerticalState(VerticalState.Fly);
            }
            else
            {
                SetHorizontalState(HorizontalState.Stop);
                SetVerticalState(VerticalState.Stop);
            }
            SetProvokeState(ProvokeState.None);
            this.HasMoveTarget = false;
            this.fly_TargetFoothold = null;
            this.relPos = Vector2.Zero;
            this.fState = FlyingState.Start;
            this.finishFlyX = false;
            this.finishFlyY = false;
            this.hSpeed = 0;
            this.vSpeed = 0;
            this.deceleratingToStop = false;
            this.downJumpStartY = null;
            this.downJumpStartFoothold = null;
            this.fallStartFoothold = null;
            this.lastCollidedVerticalWall = null;
            this.jumpStartIndex = 0;
            this._flipX = this.baseFlipX;
            this.knockbackDir = 0;
            InitCurFoothold(this.basePos);
            if (!this.CanFly)
            {
                RestoreBaseMoveXLimit();
            }
            this.hp = 100;
        }

        public void SetRegen()
        {
            SetBaseState(BaseState.Regen);
        }

        public void SetBaseIdle()
        {
            SetBaseState(BaseState.Idle);
        }

        public void SetHit()
        {
            float normal;
            if (this.flying)
            {
                normal = 1f;
            }
            else if (this.floating || !this.CanMove)
            {
                normal = 0f;
            }
            else
            {
                normal = this.curFoothold?.SlopeNormalFactor ?? 1f;
            }
            this.hSpeed = (this.FlipX ? -KnockbackSpeed : KnockbackSpeed) * normal;
            this.knockbackDir = this.FlipX ? -1 : 1;

            SetBaseState(BaseState.Hit);
            OnMobHit(new HitEventArgs());
        }

        public void SetDied(bool blockRevive = false)
        {
            this.BlockRevive = blockRevive;
            SetBaseState(BaseState.Died);
        }

        public void SetAttack()
        {
            if (this.attackIdx < 0 || this.attackType < 0) return;

            SetBaseState(BaseState.Attack);
        }

        public void SetChase()
        {
            if (this.CanChase && !this.chasing)
            {
                this.restTime = TimeSpan.Zero; // stand 모션 취소
                SetProvokeState(ProvokeState.Chase);
            }
        }

        public void DoDamage(int? dam = null)
        {
            this.hp -= dam ?? this.Random.NextVar(DamageBase, DamageRange, true);
        }

        public bool DecideDie()
        {
            return this.hp <= 0;
        }

        public string DecideAttack()
        {
            int count = attackList.Count + skillList.Count + patternList.Count;
            if (count <= 0)
            {
                this.attackIdx = -1;
                this.attackType = -1;
                return string.Empty;
            }

            var coef = this.Random.Next(count);
            if (coef < attackList.Count)
            {
                this.attackIdx = coef;
                this.attackType = 0;
            }
            else if (coef < attackList.Count + skillList.Count)
            {
                this.attackIdx = coef - attackList.Count;
                this.attackType = 1;
            }
            else
            {
                this.attackIdx = coef - attackList.Count - skillList.Count;
                this.attackType = 2;
            }
            return SelectedAttack;
        }

        public void RecoverHit()
        {
            SetBaseState(BaseState.Idle);
            SetChase();
            this.knockbackDir = 0;
        }

        public void RecoverDied()
        {
            var prev = this.hState;
            Reset();
            SetHorizontalState(this.flying ? prev : HorizontalState.Stop);
            this.PlayRegenSound = true; // 리젠 소리 제한 해제
            this.PlayDieSound = true; // 사망 소리 제한 해제
        }

        public void EndAttack()
        {
            SetBaseState(BaseState.Idle);
        }

        public void EndRegen()
        {
            SetBaseState(BaseState.Idle);
        }

        public void EnableMovement(bool value)
        {
            this.MovementEnabled = value;
            if (!this.Fixed) SetVerticalState(this.flying ? VerticalState.Fly : this.MovementEnabled ? VerticalState.Fall : VerticalState.Stop);
        }

        public void Update(TimeSpan elapsedTime)
        {
            if (this.inited != InitState.All)
            {
                return;
            }

            if (this.isRegenMotion || this.isDieMotion) return;
            if (elapsedTime > MaxFrameTime) elapsedTime = MaxFrameTime;

            if (this.MovementEnabled && !this.Fixed)
            {
                var prevPos = CurPos;
                Move(elapsedTime, prevPos);
            }

            if (this.flying || this.isHitMotion || this.isDieMotion || this.isAttackMotion || this.HasMoveTarget) return;

            this.restTime -= elapsedTime;
            if (this.restTime <= TimeSpan.Zero && !this.floating)
            {
                DecideState(CurPos);
                this.restTime = TimeSpan.FromSeconds(this.Random.NextVar(RandomRestTimeBase, RandomRestTimeRange, true));
            }
        }

        private void DecideState(Vector2 pos)
        {
            var coef = this.Random.Next(4);
            if (this.grounded)
            {
                if (this.chasing)
                {
                    switch (coef)
                    {
                        case 0:
                        case 1:
                            SetHorizontalState(HorizontalState.MoveL);
                            this._flipX = false;
                            break;

                        case 2:
                        case 3:
                            SetHorizontalState(HorizontalState.MoveR);
                            this._flipX = true;
                            break;
                    }
                }
                else if (this.CanMove)
                {
                    switch (coef)
                    {
                        case 0:
                            SetHorizontalState(HorizontalState.MoveL);
                            this._flipX = false;
                            break;

                        case 1:
                            SetHorizontalState(HorizontalState.MoveR);
                            this._flipX = true;
                            break;

                        case 2:
                        case 3:
                            SetHorizontalState(HorizontalState.Stop);
                            break;
                    }
                }
            }
        }

        private void Move(TimeSpan elapsedTime, Vector2 prevPos)
        {
            if (this.flying)
            {
                FlyToTarget(elapsedTime, prevPos);
            }
            else
            {
                MoveOnGround(elapsedTime, out var verticalElapsedTime);
                MoveOnFloating(verticalElapsedTime);
                DecideJump(CurPos);
                RandomJump();
            }
            ExecuteOthers();
            PosGuard();
        }

        private void MoveOnGround(TimeSpan elapsedTime, out TimeSpan verticalElapsedTime)
        {
            verticalElapsedTime = elapsedTime;
            if (this.downJumpStartY.HasValue || this.isDieMotion || this.isAttackMotion)
            {
                this.hSpeed = 0;
                return;
            }
            if (this.floating)
            {
                return;
            }

            float remainingTime = (float)elapsedTime.TotalSeconds;
            for (int step = 0; step < MaxMoveSteps && remainingTime > 0f; step++)
            {
                float previousSpeed = this.hSpeed;
                var curfh = this.curFoothold;
                float moveTime = UpdateGroundSpeed(remainingTime, out float startSpeed, out float acceleration);
                float deltaX = startSpeed * moveTime + 0.5f * acceleration * moveTime * moveTime;
                if (deltaX == 0f)
                {
                    remainingTime = Math.Max(0f, remainingTime - moveTime);
                    continue;
                }

                int dir = Math.Sign(deltaX);
                bool crossingBoundary = false;
                float boundaryX = 0f;
                if (curfh != null)
                {
                    boundaryX = dir < 0 ? curfh.X1 : curfh.X2;
                    float distance = Math.Max(0f, dir * (boundaryX - this.CurPos.X));
                    if (dir * deltaX > distance)
                    {
                        crossingBoundary = true;
                        float speed = dir * startSpeed;
                        float endSpeed = (float)Math.Sqrt(Math.Max(0f, speed * speed + 2f * dir * acceleration * distance));
                        float denominator = speed + endSpeed;
                        moveTime = denominator > 0f ? Math.Min(moveTime, 2f * distance / denominator) : 0f;
                        deltaX = dir * distance;
                        this.hSpeed = startSpeed + acceleration * moveTime;
                    }
                }

                float newX = crossingBoundary ? boundaryX - this.basePos.X : this.relPos.X + deltaX;
                bool decelerating = Math.Abs(this.hSpeed) < Math.Abs(previousSpeed) || previousSpeed * this.hSpeed < 0f;
                var isOutOfRange = IsEndOfAvailableRange(basePos.X + newX);
                if (isOutOfRange) // 가능 범위 밖이면 무조건 flip
                {
                    if (decelerating || this.hState == HorizontalState.Stop || this.knockbackDir != 0) // 넉백/감속 중에는 flip 없이 즉시 정지
                    {
                        this.hSpeed = 0;
                        return;
                    }

                    DoFlipX();
                    this.hSpeed = 0;
                    return;
                }

                this.relPos.X = newX;
                TryRestoreBaseMoveXLimit();
                remainingTime = Math.Max(0f, remainingTime - moveTime);
                if (!crossingBoundary)
                {
                    continue;
                }
                SnapToGround();
                var nextFH = GetNextFoothold(dir);
                var IsEndOfCurFoothold = nextFH == null;
                if (IsEndOfCurFoothold && curfh != null) // 이어진 발판 끝인 경우
                {
                    var canJumpOrFall = this.CanJump && this.knockbackDir == 0;
                    if (canJumpOrFall)
                    {
                        if (IsLastFoothold(curfh, dir)) // 마지막 발판인 경우 점프 가능 else 낙하 가능
                        {
                            float jumpSpeedX = curfh.SlopeNormalFactor > 0f ? this.hSpeed / curfh.SlopeNormalFactor : this.hSpeed;
                            canJumpOrFall = HasPossibleFoothold(this.CurPos, dir, 1000, -80, 1500, jumpSpeedX, -JumpSpeed); // 점프 가능 발판 있는지 탐색
                            if (canJumpOrFall)
                            {
                                DoJump();
                            }
                        }
                        else
                        {
                            var nextfh = dir < 0 ? curfh.PrevFH : curfh.NextFH;
                            if (nextfh != null) // 낙하는 아래쪽으로만
                            {
                                var startPosY = dir < 0 ? curfh.Y1 : curfh.Y2;
                                var endPosY = dir < 0 ? nextfh.Y1 : nextfh.Y2;
                                canJumpOrFall = startPosY <= endPosY;
                            }
                            else
                            {
                                canJumpOrFall = false;
                            }
                            var fallPos = this.CurPos;
                            canJumpOrFall = canJumpOrFall && !IsEndOfAvailableRange(fallPos.X) && HasPossibleFoothold(fallPos, dir, 1000, 0, 1500, this.hSpeed, 0, ignoredFoothold: curfh); // 낙하 가능 발판 있는지 탐색
                            if (canJumpOrFall)
                            {
                                DoFall();
                            }
                        }
                    }
                    if (!canJumpOrFall)
                    {
                        if (this.hState != HorizontalState.Stop && this.knockbackDir == 0)
                        {
                            DoFlipX();
                        }
                        this.hSpeed = 0;
                        return;
                    }

                }
                else // 이어진 발판 내 이동
                {
                    if (curfh != null && nextFH != null && curfh.SlopeNormalFactor > 0f)
                    {
                        float tangentSpeed = this.hSpeed / curfh.SlopeNormalFactor;
                        this.hSpeed = tangentSpeed * nextFH.SlopeNormalFactor;
                    }
                    SetCurFoothold(nextFH);
                    continue;
                }

                verticalElapsedTime = TimeSpan.FromSeconds(remainingTime);
                if (this.floating)
                {
                    return;
                }
            }

            if (remainingTime > 0f) // 반복 한도 넘으면 정지
            {
                this.hSpeed = 0;
            }
        }

        // ref: https://docs.openms.dev/client/physics-evidence
        /// <summary>
        /// 발판 기울기에 따라 수평 이동 속도를 조정합니다.
        /// </summary>
        /// <param name="dt">계산할 남은 이동 시간(초)</param>
        /// <param name="startSpeed">초과 속도를 유지한 구간 시작 수평 속도</param>
        /// <param name="acceleration">해당 이동 구간에 적용할 수평 가속도</param>
        /// <returns>이동 구간에 적용한 시간(초)</returns>
        private float UpdateGroundSpeed(float dt, out float startSpeed, out float acceleration)
        {
            float slope = this.curFoothold?.SlopeFactor ?? 0f;
            float normal = this.curFoothold?.SlopeNormalFactor ?? 1f;
            int input = this.hState == HorizontalState.Stop || this.knockbackDir != 0 ? 0 : this.hState == HorizontalState.MoveL ? -1 : 1;
            bool steepSlope = Math.Abs(slope) > Slip_SlopeThreshold;
            float slipScale = input * slope < 0f ? 0.5f : 1f;
            float slipForce = steepSlope ? Slip_Force * slope * slipScale : 0f;
            float force = input * Walk_Force * normal + slipForce;
            float drag = input == 0 ? Walk_Drag * normal : 0f;
            float oldSpeed = this.hSpeed;
            int dir = oldSpeed != 0f ? Math.Sign(oldSpeed) : Math.Sign(force);
            float slipLimit = steepSlope ? Math.Max(0f, this.slipSpeed) * Math.Abs(slope) * normal * slipScale : 0f;
            float limit = Math.Max(0, this.finalSpeed) * normal;
            if (dir * slope > 0f)
            {
                if (steepSlope)
                {
                    limit += slipLimit;
                }
                else
                {
                    limit *= 1f + slope * slope;
                }
            }
            if (input == 0 && steepSlope)
            {
                limit = Math.Max(limit, slipLimit);
                if (dir * slope > 0f)
                {
                    limit = Math.Min(limit, Math.Max(Math.Abs(oldSpeed), slipLimit));
                }
            }

            bool overspeed = this.knockbackDir == 0 && Math.Abs(oldSpeed) > limit;
            startSpeed = this.knockbackDir != 0 || overspeed ? oldSpeed : MathHelper.Clamp(oldSpeed, -limit, limit);
            acceleration = startSpeed == 0f ? Math.Sign(force) * Math.Max(0f, Math.Abs(force) - drag) : force - Math.Sign(startSpeed) * drag;
            float moveTime = dt;
            bool stopping = !overspeed && startSpeed * acceleration < 0f;
            bool reachingLimit = false;
            if (overspeed) // 제동
            {
                acceleration = -dir * Walk_Drag * normal;
                float limitTime = (Math.Abs(startSpeed) - limit) / Math.Abs(acceleration);
                reachingLimit = limitTime <= moveTime;
                moveTime = Math.Min(moveTime, limitTime);
            }
            else if (stopping)
            {
                moveTime = Math.Min(moveTime, -startSpeed / acceleration);
            }
            else if (dir * acceleration > 0f)
            {
                if (Math.Abs(startSpeed) >= limit)
                {
                    acceleration = 0f;
                }
                else
                {
                    float limitTime = (limit - Math.Abs(startSpeed)) / Math.Abs(acceleration);
                    reachingLimit = limitTime <= moveTime;
                    moveTime = Math.Min(moveTime, limitTime);
                }
            }
            this.hSpeed = startSpeed + acceleration * moveTime;
            if (stopping && moveTime >= -startSpeed / acceleration)
            {
                this.hSpeed = 0f;
            }
            else if (reachingLimit)
            {
                this.hSpeed = dir * limit;
            }
            this.deceleratingToStop = this.deceleratingToStop && stopping && this.hSpeed != 0f;
            return moveTime;
        }

        private void MoveOnFloating(TimeSpan elapsedTime)
        {
            if (this.grounded && !(this.isDieMotion || this.isAttackMotion)) // 발판에 스냅
            {
                SnapToGround();
            }
            else if (this.floating)
            {
                // curFoothold init 보정
                var curfhInit = this.curFoothold;
                if (this.falling && curfhInit != null && !curfhInit.IsWall &&
                    this.CurPos.X >= curfhInit.X1 && this.CurPos.X <= curfhInit.X2 &&
                    this.CurPos.Y >= FHManager.GetYOnFoothold(curfhInit, this.CurPos.X))
                {
                    SnapToGround();
                    this.vSpeed = 0;
                    this.jumpStartIndex = 0;
                    SetVerticalState(VerticalState.Stop);
                    return;
                }

                float remainingTime = (float)elapsedTime.TotalSeconds;
                bool applyGravity = true;
                for (int step = 0; step < MaxMoveSteps && remainingTime > 0f; step++)
                {
                    if (this.grounded)
                    {
                        MoveOnGround(TimeSpan.FromSeconds(remainingTime), out var verticalElapsedTime);
                        if (this.grounded)
                        {
                            SnapToGround();
                            return;
                        }
                        remainingTime = (float)verticalElapsedTime.TotalSeconds;
                        applyGravity = true;
                    }
                    if (applyGravity)
                    {
                        this.vSpeed = Math.Min(this.vSpeed + GravityAcc * remainingTime, Max_FallSpeed);
                    }
                    if (this.vSpeed > 0f)
                    {
                        SetVerticalState(VerticalState.Fall);
                    }
                    var prevPos = this.CurPos;
                    float horizontalSpeed = this.hSpeed;
                    if (this.downJumpStartY.HasValue || this.isDieMotion || this.isAttackMotion)
                    {
                        this.hSpeed = 0f;
                        horizontalSpeed = 0f;
                    }
                    else if (IsEndOfAvailableRange(prevPos.X + horizontalSpeed * remainingTime)) // 점프 중에는 X이동 정지
                    {
                        if (this.hState != HorizontalState.Stop)
                        {
                            DoFlipX();
                        }
                        this.hSpeed = 0f;
                        horizontalSpeed = 0f;
                    }
                    var nextPos = prevPos + new Vector2(horizontalSpeed, this.vSpeed) * remainingTime;
                    bool collision = CollisionTest(prevPos, nextPos, remainingTime, out float collisionTime, out bool ceiling);
                    if (!collision)
                    {
                        this.relPos = nextPos - this.basePos;
                        break;
                    }
                    remainingTime *= 1f - collisionTime;
                    applyGravity = ceiling;
                }
            }
        }

        /// <summary>
        /// 현재 X에 맞는 CurFoothold에 Y를 Snap합니다.
        /// </summary>
        private void SnapToGround()
        {
            this.relPos.Y = GetRelYOnFoothold(this.CurPos.X, this.basePos.Y);
        }

        // ref: https://docs.openms.dev/client/physics-evidence
        /// <summary>
        /// 착지 시 발판의 경사도에 따라 수평 속도를 조정합니다.
        /// </summary>
        private void ApplyLandingVelocity(float dt)
        {
            if (this.isDieMotion || this.isAttackMotion || this.curFoothold == null || this.curFoothold.IsWall || this.curFoothold.Flat)
            {
                return;
            }

            float slope = this.curFoothold.SlopeFactor;
            float normal = this.curFoothold.SlopeNormalFactor;
            float tangentSpeed = this.hSpeed * normal + this.vSpeed * slope;
            int input = this.hState == HorizontalState.Stop || this.knockbackDir != 0 ? 0 : this.hState == HorizontalState.MoveL ? -1 : 1;
            if (input * tangentSpeed < 0f)
            {
                tangentSpeed = 0f;
            }
            else
            {
                tangentSpeed *= 0.5f;
            }
            float landingSpeed = tangentSpeed * normal;
            bool steepSlope = Math.Abs(slope) > Slip_SlopeThreshold;
            float slipScale = input * slope < 0f ? 0.5f : 1f;
            float slipLimit = steepSlope ? Math.Max(0f, this.slipSpeed) * Math.Abs(slope) * normal * slipScale : 0f;
            float groundLimit = Math.Max(0, this.finalSpeed) * normal;
            if (landingSpeed * slope > 0f)
            {
                if (steepSlope)
                {
                    groundLimit += slipLimit;
                }
                else
                {
                    groundLimit *= 1f + slope * slope;
                }
            }
            if (input == 0 && steepSlope)
            {
                groundLimit = Math.Max(groundLimit, slipLimit);
            }
            landingSpeed = MathHelper.Clamp(landingSpeed, -groundLimit, groundLimit);
            if (IsEndOfAvailableRange(this.CurPos.X + landingSpeed * dt))
            {
                this.hSpeed = 0;
                return;
            }
            this.hSpeed = landingSpeed;
        }

        private void FlyToTarget(TimeSpan elapsedTime, Vector2 prevPos)
        {
            if (this.isHitMotion) // 넉백
            {
                this.hSpeed -= this.knockbackDir * Walk_Drag * (float)elapsedTime.TotalSeconds;
                if (this.hSpeed * this.knockbackDir <= 0f)
                {
                    this.hSpeed = 0f;
                }
                this.relPos.X += this.hSpeed * (float)elapsedTime.TotalSeconds;
                return;
            }
            if (this.isDieMotion || this.isAttackMotion) return;

            float gravityAcc = GravityAcc * 0.5f;
            float MaxJumpSpeed = this.SwimEnabled ? JumpSpeed * 0.8f : JumpSpeed * 0.5f;
            float MaxFallSpeed = Max_FallSpeed * 0.15f;
            float bounceSpeed = this.SwimEnabled ? -MaxJumpSpeed : -Math.Min(MaxJumpSpeed, this.finalSpeed);

            if (this.fState == FlyingState.Start) // 첫 소환 시; 같은 그룹/모든 그룹 50% 확률
            {
                SetFlyTarget(prevPos, 0.5f, differentGroup: false);
            }
            else if (this.fState == FlyingState.Idle) // 이동 완료되면 다음 타겟 탐색; 1% 확률로 다른 그룹으로
            {
                SetFlyTarget(prevPos, 0.99f, differentGroup: true);
            }

            if (this.fState == FlyingState.NoTarget) // 타겟 찾기 실패
            {
                if (this.Random.NextPercent(0.97f)) // 97% 확률로 제자리 통통 튐
                {
                    this.vSpeed += gravityAcc * (float)elapsedTime.TotalSeconds;
                    this.vSpeed = Math.Min(this.vSpeed, MaxFallSpeed);
                    var newY = this.vSpeed * (float)elapsedTime.TotalSeconds;

                    this.relPos.Y += newY;
                    if (this.CurPos.Y >= this.fly_TargetPos.Y)
                    {
                        this.vSpeed = bounceSpeed;
                        this.relPos.Y = (this.fly_TargetPos - this.basePos).Y;
                    }
                }
                else
                {
                    SetFlyTarget(prevPos, 0f, differentGroup: false); // 3% 확률로 모든 발판 그룹에서 재탐색
                }
            }

            if (this.fState == FlyingState.FlyToTarget) // 타겟 존재
            {
                if (!this.finishFlyX) // X축 이동거리 남았을 때, 이동
                {
                    var dir = this.fly_ToTargetDirX;
                    this.hSpeed += dir * Fly_Force * (float)elapsedTime.TotalSeconds;
                    this.hSpeed = MathHelper.Clamp(this.hSpeed, -this.finalSpeed, this.finalSpeed);
                    var newX = this.relPos.X + this.hSpeed * (float)elapsedTime.TotalSeconds;
                    
                    if ((dir < 0 && this.basePos.X + newX <= this.fly_TargetPos.X) ||
                            (dir > 0 && this.basePos.X + newX >= this.fly_TargetPos.X))
                    {
                        this.finishFlyX = true;
                        this.relPos.X = (this.fly_TargetPos - this.basePos).X;
                    }
                    else
                    {
                        this.relPos.X = newX;
                    }
                }
                else // X축 이동 끝일 때는 좌우 반복 이동
                {
                    var max = Math.Max(0, this.finalSpeed);
                    if (this.hState == HorizontalState.MoveL)
                    {
                        this._flipX = true;
                        this.hSpeed += Fly_Force * (float)elapsedTime.TotalSeconds;
                        if (this.hSpeed > max)
                        {
                            this.hSpeed = max;
                            SetHorizontalState(HorizontalState.MoveR, invoke: false);
                        }
                    }
                    else if (this.hState == HorizontalState.MoveR)
                    {
                        this._flipX = false;
                        this.hSpeed += -Fly_Force * (float)elapsedTime.TotalSeconds;
                        if (this.hSpeed < -max)
                        {
                            this.hSpeed = -max;
                            SetHorizontalState(HorizontalState.MoveL, invoke: false);
                        }
                    }
                    var newX = this.hSpeed * (float)elapsedTime.TotalSeconds;
                    this.relPos.X += newX;
                }

                if (!this.finishFlyY) // Y축 이동거리 남았을 때, 이동
                {
                    var dir = this.fly_ToTargetDirY;
                    if ((dir < 0 && this.vSpeed >= 0))
                    {
                        this.vSpeed = dir * MaxJumpSpeed;
                    }
                    else
                    {
                        this.vSpeed += dir * gravityAcc * (float)elapsedTime.TotalSeconds;
                    }
                    this.vSpeed = this.SwimEnabled ?
                        MathHelper.Clamp(this.vSpeed, -MaxJumpSpeed, MaxFallSpeed) :
                        MathHelper.Clamp(this.vSpeed, -this.finalSpeed, this.finalSpeed);

                    var newY = this.relPos.Y + this.vSpeed * (float)elapsedTime.TotalSeconds;
                    if ((dir < 0 && this.basePos.Y + newY <= this.fly_TargetPos.Y) ||
                            (dir > 0 && this.basePos.Y + newY >= this.fly_TargetPos.Y))
                    {
                        this.finishFlyY = true;
                        this.vSpeed = bounceSpeed;
                        this.relPos.Y = (this.fly_TargetPos - this.basePos).Y;
                    }
                    else
                    {
                        this.relPos.Y = newY;
                    }
                }
                else // Y축 이동 끝일 때는 통통 튐
                {
                    this.vSpeed += gravityAcc * (float)elapsedTime.TotalSeconds;
                    this.vSpeed = Math.Min(this.vSpeed, MaxFallSpeed);
                    var newY = this.vSpeed * (float)elapsedTime.TotalSeconds;

                    this.relPos.Y += newY;
                    if (this.CurPos.Y > this.fly_TargetPos.Y)
                    {
                        this.vSpeed = bounceSpeed;
                        this.relPos.Y = (this.fly_TargetPos - this.basePos).Y;
                    }
                }

                if (this.finishFlyX && this.finishFlyY) // 이동 완료
                {
                    EndFlyTarget();
                }
            }
        }

        private void DoFlipX()
        {
            this.deceleratingToStop = false;
            if (this.hState == HorizontalState.MoveL) this.hState = HorizontalState.MoveR;
            else this.hState = HorizontalState.MoveL;
            this._flipX = !this._flipX;
        }

        /// <summary>
        /// dir 방향으로 이동할 때, 바로 다음 발판을 반환합니다. 없다면 null을 반환합니다.
        /// </summary>
        /// <param name="dir">왼쪽으로 이동하면 음수, 아니면  양수</param>
        private FootholdItem GetNextFoothold(int dir)
        {
            var next = dir < 0 ? this.curFoothold?.PrevFH : this.curFoothold?.NextFH;
            return next != null && !next.IsWall ? next : null;
        }

        /// <summary>
        /// dir 방향으로 이동할 때, x 위치가 포함된 다음 발판을 반환합니다. 없다면 null을 반환합니다.
        /// </summary>
        /// <param name="dir">왼쪽으로 이동하면 음수, 아니면  양수</param>
        /// <param name="x">x 위치</param>
        /// <returns></returns>
        private FootholdItem GetNextFoothold(int dir, float x)
        {
            FootholdItem fh = this.curFoothold;
            if (fh != null)
            {
                this.visitedFootholds.Clear();
                if (dir < 0)
                {
                    while (true)
                    {
                        if (!this.visitedFootholds.Add(fh.ID)) return null;
                        if (x >= fh.X1)
                        {
                            return fh;
                        }
                        else
                        {
                            if (fh.PrevFH != null)
                            {
                                if (fh.PrevFH.IsWall)
                                {
                                    return null;
                                }
                                else
                                {
                                    fh = fh.PrevFH;
                                    continue;
                                }
                            }
                            else return null;
                        }
                    }
                }
                else if (dir > 0)
                {
                    while (true)
                    {
                        if (!this.visitedFootholds.Add(fh.ID)) return null;
                        if (x <= fh.X2)
                        {
                            return fh;
                        }
                        else
                        {
                            if (fh.NextFH != null)
                            {
                                if (fh.NextFH.IsWall)
                                {
                                    return null;
                                }
                                else
                                {
                                    fh = fh.NextFH;
                                    continue;
                                }
                            }
                            else return null;
                        }
                    }
                }
            }

            return fh;
        }

        /// <summary>
        /// 입력값 x가 minMovePosX와 maxMovePosX 범위를 벗어났는지 확인합니다.
        /// </summary>
        /// <param name="x"></param>
        /// <returns></returns>
        private bool IsEndOfAvailableRange(float x)
        {
            if (x < this.minMovePosX || x > this.maxMovePosX)
                return true;

            return false;
        }

        /// <summary>
        /// dir 방향으로 이동할 때, 현재 발판이 이어진 발판의 끝인지 확인합니다.
        /// </summary>
        /// <param name="fh">현재 발판</param>
        /// <param name="dir">왼쪽으로 이동하면 음수, 아니면  양수</param>
        /// <returns></returns>
        private bool IsLastFoothold(FootholdItem fh, int dir)
        {
            if (dir < 0)
            {
                if (fh.PrevFH == null)
                {
                    return true;
                }
            }
            else if (dir > 0)
            {
                if (fh.NextFH == null)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// pos 위치에서 수직 아래 가장 가까운 발판을 찾습니다. 없으면 수직 위 발판 중 가장 아래에 있는 발판을 찾습니다. 둘 다 없으면 null을 반환합니다.
        /// </summary>
        /// <param name="pos">기준 위치</param>
        /// <returns>선택한 발판. 없으면 null.</returns>
        private FootholdItem VRayCastingTest(Vector2 pos)
        {
            FootholdItem selectedBelow = null;
            FootholdItem selectedUpper = null;
            var belowY = float.MaxValue;
            var upperY = float.MinValue;
            foreach (var group in FHManager.AllFootholdGroups.Where(g => pos.X >= g.GroupArea.Left && pos.X <= g.GroupArea.Right))
            {
                foreach (var fh in group.Footholds.Where(fh => pos.X >= fh.FootholdArea.Left && pos.X <= fh.FootholdArea.Right && !fh.IsWall && !IsExcludedJumpEndpoint(fh, pos.X)).Select(fh =>
                {
                    return new
                    {
                        Foothold = fh,
                        Y = FHManager.GetYOnFoothold(fh, pos.X)
                    };
                }))
                {
                    if (fh.Y < belowY && fh.Y >= pos.Y)
                    {
                        selectedBelow = fh.Foothold;
                        belowY = fh.Y;
                    }
                    else if (fh.Y > upperY && fh.Y <= pos.Y)
                    {
                        selectedUpper = fh.Foothold;
                        upperY = fh.Y;
                    }
                }
            }
            return selectedBelow ?? selectedUpper;
        }

        /// <summary>
        /// pos 위치에서 groupID의 수직 아래 가장 가까운 발판을 찾습니다.
        /// </summary>
        /// <param name="pos"></param>
        /// <param name="groupID"></param>
        /// <returns></returns>
        private FootholdItem VRayCastingTestInCurGroup(Vector2 pos, int groupID)
        {
            FootholdItem selectedBelow = null;
            var belowY = float.MaxValue;
            var group = FHManager.GetGroupByIndex(groupID);
            if (group == null)
            {
                return null;
            }
            foreach (var fh in group.Footholds.Where(fh => pos.X >= fh.FootholdArea.Left && pos.X <= fh.FootholdArea.Right && !fh.IsWall && !IsExcludedJumpEndpoint(fh, pos.X)).Select(fh =>
            {
                return new
                {
                    Foothold = fh,
                    Y = FHManager.GetYOnFoothold(fh, pos.X)
                };
            }))
            {
                if (fh.Y < belowY && fh.Y >= pos.Y)
                {
                    selectedBelow = fh.Foothold;
                    belowY = fh.Y;
                }
            }
            return selectedBelow;
        }
        
        /// <summary>
        /// 수평 충돌이 발생했는지 확인합니다.
        /// </summary>
        /// <param name="prevPos">이전 위치</param>
        /// <param name="nextPos">다음 위치</param>
        /// <param name="useCurFootholdGroup">curFootholdGroupID에 해당하는 group에서만 수평 충돌을 확인할지 결정합니다.</param>
        /// <param name="collisionTime">이동 선분에서 최초 충돌 시점의 비율(0~1). 충돌이 없으면 PositiveInfinity.</param>
        /// <returns>수평 충돌 발생 시, 발생한 FootholdItem</returns>
        private FootholdItem HCollisionTest(Vector2 prevPos, Vector2 nextPos, bool useCurFootholdGroup, out float collisionTime)
        {
            collisionTime = float.PositiveInfinity;
            FootholdItem selected = null;
            var dir = prevPos.X > nextPos.X ? -1 : 1;
            var ydir = prevPos.Y > nextPos.Y ? -1 : 1; // vSpeed < 0 일때는 Reversed 발판까지 탐지
            int gi = -1;
            FootholdItem rayFoothold;
            if (useCurFootholdGroup)
            {
                gi = this.curFootholdGroupID;
                rayFoothold = VRayCastingTestInCurGroup(prevPos, gi);
            }
            else // 수직 아래 가장 가까운 발판 그룹 찾기, 없으면 위 발판 중 가장 아래에 있는 발판 그룹
            {
                rayFoothold = VRayCastingTest(prevPos);
                gi = rayFoothold?.GroupIndex ?? -1;
            }

            if (gi != -1)
            {
                var group = FHManager.GetGroupByIndex(gi);
                if (group != null)
                {
                    foreach (var fh in group.Footholds.Where(f => (f.Vertical || (ydir < 0 && f.Reversed)) &&
                        FootholdManager.GetCandidateFootholds(f, prevPos, nextPos)))
                    {
                        if (IsBlockingContact(fh, prevPos, nextPos, out float time) && time < collisionTime)
                        {
                            selected = fh;
                            collisionTime = time;
                        }
                    }
                }
            }

            // 기준 발판에서 이동 방향으로 연결된 다른 그룹의 Wall도 확인
            if (rayFoothold != null && prevPos.X != nextPos.X)
            {
                var fh = dir < 0 ? rayFoothold.PrevFH : rayFoothold.NextFH;
                this.visitedFootholds.Clear();
                this.visitedFootholds.Add(rayFoothold.ID);
                while (fh != null && this.visitedFootholds.Add(fh.ID))
                {
                    if (fh.GroupIndex != gi && (fh.Vertical || (ydir < 0 && fh.Reversed)) &&
                        FootholdManager.GetCandidateFootholds(fh, prevPos, nextPos) &&
                        IsBlockingContact(fh, prevPos, nextPos, out float time) && time < collisionTime)
                    {
                        selected = fh;
                        collisionTime = time;
                    }
                    fh = dir < 0 ? fh.PrevFH : fh.NextFH;
                }
            }
            return selected;
        }

        /// <summary>
        /// 수평 또는 수직 충돌이 발생했는지 확인하고, 발생 시 이벤트를 처리합니다.
        /// </summary>
        /// <param name="prevPos">이전 위치</param>
        /// <param name="nextPos">다음 위치</param>
        /// <param name="dt">검사할 이동 구간의 시간(초)</param>
        /// <param name="collisionTime">이동 선분에서 최초 충돌 시점의 비율(0~1). 충돌이 없으면 PositiveInfinity.</param>
        /// <param name="ceiling">상승 중 수직이 아닌 Reversed 발판에 충돌했는지 여부</param>
        /// <returns>수평 또는 수직 충돌의 발생 여부</returns>
        private bool CollisionTest(Vector2 prevPos, Vector2 nextPos, float dt, out float collisionTime, out bool ceiling)
        {
            // 수평 이동시 벽 충돌 체크
            // 현재 발판 그룹에서 벗어난 경우, 발판 그룹을 재탐색, 아니면 현재 발판 그룹의 수직 발판 대상. next, prev로 이어진 발판도 포함.
            var useCurFootholdGroup = VRayCastingTestInCurGroup(prevPos, this.curFootholdGroupID) != null;
            var hfh = HCollisionTest(prevPos, nextPos, useCurFootholdGroup, out float wallTime);

            // floating에서 바닥 착지 체크
            FootholdItem landing = null;
            float landingTime = float.PositiveInfinity;
            if (this.floating)
            {
                foreach (var group in FHManager.AllFootholdGroups.Where(g => FootholdManager.GetCandidateGroups(g, prevPos, nextPos)))
                {
                    foreach (var fh in group.Footholds.Where(f => !f.IsWall && FootholdManager.GetCandidateFootholds(f, prevPos, nextPos)))
                    {
                        if (fh == this.fallStartFoothold || !IsBlockingContact(fh, prevPos, nextPos, out float time))
                        {
                            continue;
                        }
                        float landingX = prevPos.X + (nextPos.X - prevPos.X) * time;
                        if (IsExcludedJumpEndpoint(fh, landingX))
                        {
                            continue;
                        }
                        float landingY = prevPos.Y + (nextPos.Y - prevPos.Y) * time;
                        if (this.downJumpStartY.HasValue && (fh == this.downJumpStartFoothold || landingY <= this.downJumpStartY.Value))
                        {
                            continue;
                        }

                        // 마지막 수직 벽 충돌을 기준으로 반대편 발판 착지 제외
                        var landingWall = hfh != null && hfh.Vertical && Math.Abs(wallTime - time) <= CollisionTimeTolerance
                            ? hfh
                            : this.lastCollidedVerticalWall;
                        if (landingWall != null && Math.Abs(landingX - landingWall.X1) <= WallContactTolerance)
                        {
                            bool validSide = landingWall.LeftWall ? fh.X2 > landingWall.X1 : fh.X1 < landingWall.X1;
                            if (!validSide)
                            {
                                continue;
                            }
                        }
                        if (time < landingTime)
                        {
                            landing = fh;
                            landingTime = time;
                        }
                    }
                }
            }

            // 수평 or 수직 먼저 충돌한 것 검사
            collisionTime = Math.Min(wallTime, landingTime);
            ceiling = false;
            if (float.IsPositiveInfinity(collisionTime))
            {
                return false;
            }

            // 충돌점 확정
            var contact = Vector2.Lerp(prevPos, nextPos, collisionTime);
            this.relPos = contact - this.basePos;

            // 벽 충돌 경우
            bool wallContact = hfh != null && Math.Abs(wallTime - collisionTime) <= CollisionTimeTolerance;
            if (wallContact)
            {
                HandleHCollision(hfh, contact, ref contact);
                ceiling = hfh.Reversed;
            }

            // 바닥 충돌 경우
            if (landing != null && Math.Abs(landingTime - collisionTime) <= CollisionTimeTolerance)
            {
                contact.X = MathHelper.Clamp(contact.X, landing.X1, landing.X2);
                contact.Y = FHManager.GetYOnFoothold(landing, contact.X);
                this.relPos = contact - this.basePos;
                HandleFallVCollision(landing); // 착지한 발판으로 curFoothold와 curFootholdGroup 변경
                ApplyLandingVelocity(dt * (1f - collisionTime));
                if (wallContact)
                {
                    this.hSpeed = 0f;
                }
                this.vSpeed = 0f;
                this.HasMoveTarget = false;
                SetVerticalState(VerticalState.Stop);
            }
            return true;
        }

        /// <summary>
        /// 점프 출발 끝점과 같은 X에서, 반대쪽으로 뻗은 발판의 끝점을 제외합니다.
        /// </summary>
        private bool IsExcludedJumpEndpoint(FootholdItem fh, float x)
        {
            if (this.jumpStartIndex == 0 || fh.IsWall || Math.Abs(x - this.jumpStartX) > WallContactTolerance)
            {
                return false;
            }
            return this.jumpStartIndex == 1
                ? Math.Abs(fh.X2 - this.jumpStartX) <= WallContactTolerance
                : Math.Abs(fh.X1 - this.jumpStartX) <= WallContactTolerance;
        }

        /// <summary>
        /// 이동 방향을 보고 실제로 충돌할 발판인지 확인합니다.
        /// </summary>
        private bool IsBlockingContact(FootholdItem fh, Vector2 prevPos, Vector2 nextPos, out float time)
        {
            time = 0f;
            var delta = nextPos - prevPos;
            if (fh.Vertical)
            {
                if (delta.X == 0f || (delta.X < 0f ? !fh.LeftWall || prevPos.X < fh.X1 : !fh.RightWall || prevPos.X > fh.X1))
                {
                    return false;
                }
            }
            else
            {
                float approach = (fh.X2 - fh.X1) * delta.Y - (fh.Y2 - fh.Y1) * delta.X;
                if (approach <= 0f || (fh.Reversed && delta.Y >= 0f))
                {
                    return false;
                }
            }
            return FootholdManager.TryGetIntersectionTime(fh, prevPos, nextPos, out time);
        }

        /// <summary>
        /// 낙하 시, 수직 충돌한 발판으로 curFoothold와 curFootholdGroup을 변경합니다.
        /// </summary>
        /// <param name="fh">충돌한 발판</param>
        private void HandleFallVCollision(FootholdItem fh)
        {
            if (fh.IsWall) return;

            this.downJumpStartY = null;
            this.downJumpStartFoothold = null;
            this.fallStartFoothold = null;
            this.lastCollidedVerticalWall = null;
            this.jumpStartIndex = 0;
            SetCurFoothold(fh);
        }

        /// <summary>
        /// 수평 충돌한 발판 기준으로 수평 이동을 정지합니다. nextPos 값이 보정됩니다.
        /// </summary>
        /// <param name="fh">충돌한 발판</param>
        /// <param name="prevPos">이전 위치</param>
        /// <param name="nextPos">다음 위치</param>
        private void HandleHCollision(FootholdItem fh, Vector2 prevPos, ref Vector2 nextPos)
        {
            if (!fh.IsWall) return;

            if (fh.Vertical)
            {
                this.lastCollidedVerticalWall = fh;
            }
            SetHorizontalState(HorizontalState.Stop);
            this.hSpeed = 0;
            nextPos.X = fh.Vertical ? fh.X1 : prevPos.X;
            this.relPos.X = nextPos.X - this.basePos.X;
            if (fh.Reversed)
            {
                this.relPos.Y = nextPos.Y - this.basePos.Y;
                this.vSpeed = 0;
                SetVerticalState(VerticalState.Fall);
            }
        }

        /// <summary>
        /// curFoothold에서 x 위치의 높이값과 y의 차이를 반환합니다.
        /// </summary>
        /// <param name="x"></param>
        /// <param name="y"></param>
        /// <returns></returns>
        private float GetRelYOnFoothold(float x, float y)
        {
            var fh = this.curFoothold;
            if (fh != null && !fh.Vertical)
            {
                return FHManager.GetYOnFoothold(fh, x) - y;
            }
            return float.MaxValue;
        }

        private void DecideJump(Vector2 pos)
        {
            if (!this.grounded || !this.CanJump || this.HasMoveTarget || this.hState == HorizontalState.Stop) return;

            if (this.hSpeed == 0)
            {
                return;
            }
            bool canJump = false;
            float x = pos.X;
            int dir = Math.Sign(this.hSpeed);
            var fh = this.curFoothold;
            if ((x >= this.minMovePosX || dir > 0) &&
                (x <= this.maxMovePosX || dir < 0) &&
                fh != null)
            {
                FootholdItem nextfh = fh;
                FootholdItem endfh = fh;
                Vector2 fallPos = pos;
                var next = dir < 0 ? fh.Prev : fh.Next;

                var minJumpTriggerDistance = this.jumpTriggerDistance - JumpTriggerDistanceRange;
                var maxJumpTriggerDistance = this.jumpTriggerDistance + JumpTriggerDistanceRange;

                this.visitedFootholds.Clear();
                while (true) // 발판 끝부터 거리 확인
                {
                    if (!this.visitedFootholds.Add(next)) return;
                    if (next == 0)
                    {
                        endfh = nextfh;
                        var d = Math.Abs((dir < 0 ? nextfh.X1 : nextfh.X2) - x);
                        if (!(d <= maxJumpTriggerDistance && d >= minJumpTriggerDistance))
                        {
                            return;
                        }
                        else break;
                    }
                    else if ((nextfh = dir < 0 ? nextfh.PrevFH : nextfh.NextFH) != null)
                    {
                        bool jumpSlope = dir * nextfh.SlopeFactor < 0f
                            && Math.Abs(nextfh.SlopeFactor) > Slip_SlopeThreshold
                            && Walk_Force * nextfh.SlopeNormalFactor <= Slip_Force * Math.Abs(nextfh.SlopeFactor) * 0.5f;
                        if (nextfh.IsWall || jumpSlope)
                        {
                            float obstacleX = jumpSlope && !nextfh.IsWall ? (dir < 0 ? nextfh.X2 : nextfh.X1) : (dir < 0 ? nextfh.X1 : nextfh.X2);
                            var d = Math.Abs(obstacleX - x);
                            if (d <= maxJumpTriggerDistance && d >= minJumpTriggerDistance)
                            {
                                endfh = nextfh;
                                break;
                            }
                            else return;
                        }
                        else
                        {
                            next = dir < 0 ? nextfh.Prev : nextfh.Next;
                            continue;
                        }
                    }
                    else return;
                }

                var limitX1 = dir < 0 ? Math.Max(Math.Min(0, this.minMovePosX - x), -170) : Math.Min(Math.Max(0, this.maxMovePosX - x), 170);
                float jumpSpeedX = fh.SlopeNormalFactor > 0f ? this.hSpeed / fh.SlopeNormalFactor : this.hSpeed;
                canJump = HasPossibleFoothold(new Vector2(x, this.CurPos.Y), dir, Math.Abs(limitX1), -80, 0, jumpSpeedX, -JumpSpeed, sameGroup: true); // 점프 가능 발판 있는지 탐색
                if (canJump)
                {
                    DoJump();
                    this.HasMoveTarget = true; // 목표까지 상태 결정 차단
                }
            }
        }

        public bool HasPossibleFoothold(Vector2 pos, int dir, float limitX, int minLimitY, int maxLimitY, float horizontalSpeed, float startVSpeed = 0f, bool sameGroup = false, FootholdItem ignoredFoothold = null)
        {
            if (limitX == 0 || maxLimitY - minLimitY == 0) return false;

            var minY = pos.Y + minLimitY;
            var maxY = pos.Y + maxLimitY;
            var minX = dir < 0 ? pos.X - limitX : pos.X;
            var maxX = dir < 0 ? pos.X : pos.X + limitX;

            var excludedFoothold = ignoredFoothold ?? this.fallStartFoothold;
            var hSpeed = horizontalSpeed;
            var vSpeed = startVSpeed;
            var dt = 1 / 30f; // 30프레임으로 이동경로 시뮬레이션
            var timestamps = Math.Max(1, Math.Max((int)Math.Ceiling(limitX / Math.Max(1f, Math.Abs(hSpeed) * dt)), (int)Math.Ceiling((maxLimitY - minLimitY) / Math.Max(1f, Max_FallSpeed * dt))));
            var hPos = pos.X;
            var vPos = pos.Y;
            var prevPos = pos;
            var nextPos = pos;

            var candidateGroups = FHManager.AllFootholdGroups.Where(g => (sameGroup ? g.Index == this.curFootholdGroupID : true) &&
                FootholdManager.GetCandidateGroups(g, new Vector2(minX, minY), new Vector2(maxX, maxY))).ToList();
            for (int i = 0; i < timestamps; i++)
            {
                prevPos = nextPos;
                hPos += hSpeed * (float)dt;
                hPos = Math.Min(Math.Max(hPos, this.minMovePosX), this.maxMovePosX);
                vSpeed += GravityAcc * (float)dt;
                vSpeed = Math.Min(vSpeed, Max_FallSpeed);
                vPos += vSpeed * (float)dt;
                nextPos = new Vector2(hPos, vPos);

                var hfh = HCollisionTest(prevPos, nextPos, useCurFootholdGroup: true, out float wallTime);
                if (vSpeed < 0)
                {
                    if (hfh != null)
                    {
                        break;
                    }
                    continue;
                }
                if ((nextPos.X <= minX) || (nextPos.X >= maxX))
                {
                    break;
                }
                if ((nextPos.Y <= minY) || (nextPos.Y >= maxY))
                {
                    break;
                }

                float landingTime = float.PositiveInfinity;
                foreach (var group in candidateGroups)
                {
                    foreach (var fh in group.Footholds)
                    {
                        if (!fh.IsWall && fh != excludedFoothold && IsBlockingContact(fh, prevPos, nextPos, out float time) && time < landingTime)
                        {
                            landingTime = time;
                        }
                    }
                }
                if (!float.IsPositiveInfinity(landingTime) && landingTime <= wallTime + CollisionTimeTolerance)
                {
                    return true;
                }
                if (hfh != null)
                {
                    break;
                }
            }
            return false;
        }

        private void RandomJump()
        {
            if (this.deceleratingToStop && this.hState == HorizontalState.Stop && this.hSpeed != 0f) // 정지로 감속 중에는 점프 x
            {
                return;
            }

            if (!this.HasMoveTarget && this.CanJump && this.grounded)
            {
                if (this.Random.NextPercent(RandomJumpProb)) // RandomJumpProb 확률로 점프
                {
                    if (this.Random.NextPercent(0.5f))
                    {
                        DoJump();
                    }
                    else
                    {
                        DoDownJump();
                    }
                }
            }
        }

        /// <summary>
        /// 점프 시작 지점이 발판 끝인지 기록합니다.
        /// </summary>
        private void MarkJumpEndpoint()
        {
            this.jumpStartIndex = 0;
            var curfh = this.curFoothold;
            if (curfh != null && !curfh.IsWall)
            {
                if (Math.Abs(this.CurPos.X - curfh.X1) <= WallContactTolerance)
                {
                    this.jumpStartX = curfh.X1;
                    this.jumpStartIndex = 1;
                }
                else if (Math.Abs(this.CurPos.X - curfh.X2) <= WallContactTolerance)
                {
                    this.jumpStartX = curfh.X2;
                    this.jumpStartIndex = 2;
                }
            }
        }

        private void DoJump()
        {
            MarkJumpEndpoint();

            // 경사 발판에서 점프 시 수평 속도 보정
            float normal = this.curFoothold?.SlopeNormalFactor ?? 1f;
            if (this.grounded && normal > 0f)
            {
                this.hSpeed /= normal;
            }

            this.vSpeed = -JumpSpeed;
            this.curFoothold = null;
            SetVerticalState(VerticalState.Jump);
        }

        private void DoDownJump()
        {
            if (!this.DownJumpEnabled)
            {
                DoJump();
                return;
            }

            MarkJumpEndpoint();

            var pos = this.CurPos;
            var group = FHManager.GetGroupByIndex(this.curFootholdGroupID);
            var startY = this.curFoothold == null ? pos.Y : FHManager.GetYOnFoothold(this.curFoothold, pos.X);
            var hasBelowFoothold = group != null && group.Footholds.Any(fh =>
                !fh.IsWall && fh != this.curFoothold && pos.X >= fh.FootholdArea.Left && pos.X <= fh.FootholdArea.Right &&
                !IsExcludedJumpEndpoint(fh, pos.X) &&
                FHManager.GetYOnFoothold(fh, pos.X) >= startY + 1 && FHManager.GetYOnFoothold(fh, pos.X) <= startY + MaxDownJumpHeight);
            if (!hasBelowFoothold)
            {
                DoJump();
                return;
            }

            this.hSpeed = 0;
            this.downJumpStartY = startY;
            this.downJumpStartFoothold = this.curFoothold;
            this.vSpeed = -JumpSpeed * 0.5f;
            this.curFoothold = null;
            SetVerticalState(VerticalState.Jump);
        }

        private void DoFall()
        {
            this.jumpStartIndex = 0;
            this.fallStartFoothold = this.curFoothold;
            this.curFoothold = null;
            SetVerticalState(VerticalState.Fall);
        }

        /// <summary>
        /// 비행 타겟 위치를 설정합니다.
        /// </summary>
        /// <param name="pos"></param>
        /// <param name="sameGroupProb"></param>
        /// <param name="differentGroup"></param>
        private void SetFlyTarget(Vector2 pos, float sameGroupProb, bool differentGroup)
        {
            var dir = this.hState == HorizontalState.MoveL ? -1 : 1;
            List<FootholdItem> candidateFHs = new List<FootholdItem>();
            if (this.Random.NextPercent(sameGroupProb)) // 같은 그룹
            {
                candidateFHs = FHManager.AllFootholdGroups.Where(g => g.Index == this.curFootholdGroupID).SelectMany(g => g.Footholds).Where(f => !f.IsWall).ToList();
            }
            else
            {
                if (differentGroup) // 다른 그룹
                {
                    candidateFHs = FHManager.AllFootholdGroups.Where(g => g.Index != this.curFootholdGroupID).SelectMany(g => g.Footholds).Where(f => !f.IsWall).ToList();
                }
                
                if (!differentGroup || candidateFHs.Count == 0) // 모든 그룹
                {
                    var groupCount = FHManager.AllFootholdGroups.Count;
                    if (groupCount > 0)
                    {
                        var selectedGroup = FHManager.AllFootholdGroups[this.Random.Next(groupCount)];
                        candidateFHs = selectedGroup.Footholds.Where(f => !f.IsWall).ToList();
                    }
                }
            }

            var candidateCount = candidateFHs.Count;
            while (candidateCount > 0)
            {
                var selected = candidateFHs[this.Random.Next(candidateCount)];

                if (selected != null)
                {
                    var pos1 = new Vector2(selected.X1, selected.Y1);
                    var pos2 = new Vector2(selected.X2, selected.Y2);

                    var forbidXMin = pos.X - 15; // x축 +-15px이내로는 이동 제한
                    var forbidXMax = pos.X + 15;

                    var segments = new List<Tuple<float, float>>();
                    if (selected.X1 < forbidXMin && selected.X1 >= this.minMovePosX)
                        segments.Add(new Tuple<float, float>(selected.X1, Math.Min(selected.X2, forbidXMin)));
                    if (selected.X2 > forbidXMax && selected.X2 <= this.maxMovePosX)
                        segments.Add(new Tuple<float, float>(Math.Max(selected.X1, forbidXMax), selected.X2));

                    if (segments.Count == 0)
                    {
                        candidateFHs.Remove(selected);
                        candidateCount--;
                        continue;
                    }

                    var selectedSegment = segments[this.Random.Next(segments.Count)];
                    var x = this.Random.NextVar((selectedSegment.Item1 + selectedSegment.Item2) / 2f, (selectedSegment.Item2 - selectedSegment.Item1) / 2f);
                    var y = FHManager.GetYOnFoothold(selected, x);

                    y += this.Random.NextVar(-15, 20); // 랜덤 높이 (-35 ~ 5px)

                    var dx = x - pos.X;
                    var dy = y - pos.Y;
                    this.fly_ToTargetDirX = dx < 0 ? -1 : 1;
                    this.fly_ToTargetDirY = dy < 0 ? -1 : 1;
                    if (fly_ToTargetDirX < 0)
                    {
                        this._flipX = false;
                        SetHorizontalState(HorizontalState.MoveL, invoke: false);
                    }
                    else if (fly_ToTargetDirX > 0)
                    {
                        this._flipX = true;
                        SetHorizontalState(HorizontalState.MoveR, invoke: false);
                    }

                    this.fly_TargetFoothold = selected;
                    this.fly_TargetPos = new Vector2(x, y);

                    if (this.curFootholdGroupID != FHManager.GetGroupIndexByFoothold(selected)) // 발판 그룹 전환; fly 레이어로 변경 (-1)
                        SetCurFoothold(null);
                    this.HasMoveTarget = true;
                    this.fState = FlyingState.FlyToTarget;
                    return;
                }
            }

            this.fState = FlyingState.NoTarget; // 후보 없음
        }

        /// <summary>
        /// 비행 완료 후 상태를 설정합니다.
        /// </summary>
        private void EndFlyTarget()
        {
            SetCurFoothold(this.fly_TargetFoothold);
            this.fly_TargetFoothold = null;
            this.HasMoveTarget = false;
            this.fState = FlyingState.Idle;
            this.finishFlyX = false;
            this.finishFlyY = false;
        }

        private void ExecuteOthers()
        {

        }

        /// <summary>
        /// 의도치 않게 맵 밖을 크게 벗어난 경우, 초기화합니다.
        /// </summary>
        private void PosGuard()
        {
            if (this.MovementEnabled)
            {
                var x = CurPos.X;
                var y = CurPos.Y;
                if (x < availableArea.Left - PosGuardMargin || x > availableArea.Right + PosGuardMargin ||
                    y < availableArea.Top - PosGuardMargin || y > availableArea.Bottom + PosGuardMargin)
                {
                    SetDied();
                }
            }
        }

        /// <summary>
        /// curFoothold와 curFootholdGroup을 newFH로 갱신합니다.
        /// </summary>
        /// <param name="newFH">대상 발판</param>
        private void SetCurFoothold(FootholdItem newFH)
        {
            if (this.curFootholdID == (newFH?.ID ?? -1)) return;
            int prevFootholdGroupID = this.curFootholdGroupID;
            this.curFoothold = newFH;
            this.curFootholdGroupID = newFH?.GroupIndex ?? -1;
            if (this.inited == InitState.All && !this.CanFly && this.curFootholdGroupID >= 0)
            {
                if (this.curFootholdGroupID != prevFootholdGroupID)
                {
                    UpdateMoveXLimit();
                }
                TryRestoreBaseMoveXLimit();
            }
            SetLayer(this.curFoothold);
        }

        /// <summary>
        /// 첫 소환 시, pos 위치에서 적절한 발판으로 snap합니다.
        /// </summary>
        /// <param name="pos"></param>
        private void InitCurFoothold(Vector2 pos) // Init: 발판에 snap
        {
            FootholdItem selectedBelow = null;
            FootholdItem selectedUpper = null;
            var belowY = float.MaxValue;
            var upperY = float.MinValue;
            foreach (var group in FHManager.AllFootholdGroups.Where(g => pos.X >= g.GroupArea.Left && pos.X <= g.GroupArea.Right))
            {
                foreach (var fh in group.Footholds.Where(fh => !fh.IsWall && pos.X >= fh.FootholdArea.Left && pos.X <= fh.FootholdArea.Right).Select(fh =>
                {
                    return new
                    {
                        Foothold = fh,
                        Y = FHManager.GetYOnFoothold(fh, pos.X)
                    };
                }))
                {
                    if (fh.Y < belowY && fh.Y >= pos.Y)
                    {
                        selectedBelow = fh.Foothold;
                        belowY = fh.Y;
                    }
                    else if (fh.Y > upperY && fh.Y <= pos.Y)
                    {
                        selectedUpper = fh.Foothold;
                        upperY = fh.Y;
                    }
                }
            }
            if (selectedBelow != null || selectedUpper != null)
            {
                FootholdItem finalSelected = null;
                if (selectedBelow != null && selectedUpper != null)
                    finalSelected = pos.Y - upperY <= 15 && pos.Y - upperY <= belowY - pos.Y ? selectedUpper : selectedBelow;
                else finalSelected = selectedBelow ?? selectedUpper;

                if (finalSelected != null)
                {
                    SetCurFoothold(finalSelected);
                    SetVerticalState(this.flying ? VerticalState.Fly : this.MovementEnabled ? VerticalState.Fall : VerticalState.Stop);
                    this.fly_TargetPos.Y = Math.Max(finalSelected.Y1, finalSelected.Y2);
                    return;
                }
            }

            // 초기 발판 찾기 실패
            this.curFoothold = null;
            this.curFootholdGroupID = -1;
            this.Fixed = true;
        }

        /// <summary>
        /// 이동할 수 있는 x 범위를 설정합니다.
        /// </summary>
        private void InitMoveXLimit()
        {
            int areaMin = this.availableArea.Left;
            int areaMax = this.availableArea.Right;

            // 소환된 몹은 기본적으로 rx0 rx1 정보 없음 -> 현재 발판 그룹 기준으로 이동 제한 설정
            if (this.Summoned)
            {
                var group = FHManager.GetGroupByIndex(this.curFootholdGroupID);
                Rectangle groupArea = group?.GroupArea ?? this.availableArea;
                int groupMargin = group == null ? 0 : GetMoveXLimitMargin(groupArea);
                this.minMovePosX = Math.Max(this.rx0 ?? (groupArea.Left + groupMargin), areaMin);
                this.maxMovePosX = Math.Min(this.rx1 ?? (groupArea.Right - groupMargin), areaMax);

                // 첫 소환 위치까지 이동 제한 확장
                if (this.basePos.X < this.minMovePosX)
                {
                    this.minMovePosX = (int)this.basePos.X;
                }
                else if (this.basePos.X > this.maxMovePosX)
                {
                    this.maxMovePosX = (int)this.basePos.X;
                }
                return;
            }

            // rx0, rx1 기반 이동 제한
            this.minMovePosX = Math.Max(this.rx0 ?? areaMin, areaMin);
            this.maxMovePosX = Math.Min(this.rx1 ?? areaMax, areaMax);

            // 첫 소환 위치까지 이동 제한 확장
            if (this.basePos.X < this.minMovePosX)
            {
                this.minMovePosX = (int)this.basePos.X;
            }
            else if (this.basePos.X > this.maxMovePosX)
            {
                this.maxMovePosX = (int)this.basePos.X;
            }

            // 평평한 발판인 경우, 같은 발판 그룹의 flat 끝에서 +-20px까지 이동 제한 확장
            // 확장o : 251010403/life/2, 800010100/life/1000 ...
            // 확장x : 101020100/life/2 ...
            var fh = this.curFoothold;
            if (fh != null && fh.Flat)
            {
                FootholdItem prevfh = fh;
                FootholdItem nextfh = fh;
                int min = fh.FootholdArea.Left + MoveXLimitMargin;
                int max = fh.FootholdArea.Right - MoveXLimitMargin;

                this.visitedFootholds.Clear();
                while (true)
                {
                    if (!this.visitedFootholds.Add(prevfh.ID)) break;
                    if (prevfh.PrevFH != null && prevfh.PrevFH.Flat)
                    {
                        prevfh = prevfh.PrevFH;
                        min = prevfh.FootholdArea.Left + MoveXLimitMargin;
                    }
                    else break;
                }
                this.visitedFootholds.Clear();
                while (true)
                {
                    if (!this.visitedFootholds.Add(nextfh.ID)) break;
                    if (nextfh.NextFH != null && nextfh.NextFH.Flat)
                    {
                        nextfh = nextfh.NextFH;
                        max = nextfh.FootholdArea.Right - MoveXLimitMargin;
                    }
                    else break;
                }

                if (this.minMovePosX > min)
                {
                    this.minMovePosX = min;
                }
                if (this.maxMovePosX < max)
                {
                    this.maxMovePosX = max;
                }
            }
        }

        private void UpdateMoveXLimit()
        {
            RestoreBaseMoveXLimit();
            // 발판 그룹이 처음과 다르면 이동 제한 확장 시도
            if (this.curFootholdGroupID != this.baseFootholdGroup)
            {
                FootholdGroup group = FHManager.GetGroupByIndex(this.curFootholdGroupID);
                if (group != null)
                {
                    int margin = GetMoveXLimitMargin(group.GroupArea);
                    this.minMovePosX = Math.Min(this.baseMinMoveX, group.GroupArea.Left + margin);
                    this.maxMovePosX = Math.Max(this.baseMaxMoveX, group.GroupArea.Right - margin);
                }
            }

            // 현재 위치만큼 확장
            float x = this.CurPos.X;
            this.minMovePosX = Math.Min(this.minMovePosX, (int)Math.Floor(x));
            this.maxMovePosX = Math.Max(this.maxMovePosX, (int)Math.Ceiling(x));
            this.baseMoveXLimitAdjusted = this.curFootholdGroupID == this.baseFootholdGroup &&
                (this.minMovePosX != this.baseMinMoveX || this.maxMovePosX != this.baseMaxMoveX);
        }

        private void TryRestoreBaseMoveXLimit()
        {
            if (this.baseMoveXLimitAdjusted && this.curFootholdID == this.baseFoothold &&
                this.CurPos.X >= this.baseMinMoveX && this.CurPos.X <= this.baseMaxMoveX)
            {
                RestoreBaseMoveXLimit();
            }
        }

        private void RestoreBaseMoveXLimit()
        {
            this.minMovePosX = this.baseMinMoveX;
            this.maxMovePosX = this.baseMaxMoveX;
            this.baseMoveXLimitAdjusted = false;
        }

        private static int GetMoveXLimitMargin(Rectangle area)
        {
            return Math.Min(MoveXLimitMargin, Math.Max(0, area.Width - MoveXLimitMargin) / 2);
        }

        #region Events
        public event EventHandler<StateChangedEventArgs> StateChanged;
        public event EventHandler<LayerChangedEventArgs> LayerChanged;
        public event EventHandler<HitEventArgs> MobHit;

        protected virtual void OnStateChanged(StateChangedEventArgs e)
            => StateChanged?.Invoke(this, e);
        protected virtual void OnLayerChanged(LayerChangedEventArgs e)
            => LayerChanged?.Invoke(this, e);
        protected virtual void OnMobHit(HitEventArgs e)
            => MobHit?.Invoke(this, e);

        private void SetBaseState(BaseState state, bool invoke = true)
        {
            if (this.bState == state) return;
            var prev = this.bState;
            this.bState = state;
            if (invoke) OnStateChanged(new StateChangedEventArgs(StateType.Base, prev, this.bState, this.hState, this.vState, this.pState));
        }

        private void SetHorizontalState(HorizontalState state, bool invoke = true)
        {
            if (this.hState == state) return;
            var prev = this.hState;
            this.deceleratingToStop = state == HorizontalState.Stop && (prev == HorizontalState.MoveL || prev == HorizontalState.MoveR) && this.grounded && this.hSpeed != 0f;
            this.hState = state;
            if (invoke) OnStateChanged(new StateChangedEventArgs(StateType.Horizontal, prev, this.bState, this.hState, this.vState, this.pState));
        }

        private void SetVerticalState(VerticalState state, bool invoke = true)
        {
            if (state != VerticalState.Stop)
            {
                this.deceleratingToStop = false;
            }
            if (this.vState == state) return;
            var prev = this.vState;
            this.vState = state;
            if (invoke) OnStateChanged(new StateChangedEventArgs(StateType.Vertical, prev, this.bState, this.hState, this.vState, this.pState));
        }

        private void SetProvokeState(ProvokeState state, bool invoke = true)
        {
            if (this.pState == state) return;
            var prev = this.pState;
            this.pState = state;
            if (invoke) OnStateChanged(new StateChangedEventArgs(StateType.Provoke, prev, this.bState, this.hState, this.vState, this.pState));
        }

        private void SetLayer(FootholdItem nextfh, bool invoke = true)
        {
            var nextLayer = FHManager.GetLayerByFoothold(nextfh);
            if (this.curLayer == nextLayer) return;
            this.curLayer = nextLayer;
            var prevfh = this.curLayerFootholdID;
            this.curLayerFoothold = nextfh;
            if (invoke) OnLayerChanged(new LayerChangedEventArgs(prevfh, this.curLayerFootholdID));
        }

        public class StateChangedEventArgs : EventArgs
        {
            public StateChangedEventArgs(StateType sType, Enum prev, BaseState bState, HorizontalState hState, VerticalState vState, ProvokeState pState)
            {
                this.StateType = sType;
                this.PrevState = prev;
                this.BState = bState;
                this.HState = hState;
                this.VState = vState;
                this.PState = pState;
            }

            public StateType StateType { get; }
            public Enum PrevState { get; }
            public BaseState BState { get; }
            public HorizontalState HState { get; }
            public VerticalState VState { get; }
            public ProvokeState PState { get; }
        }

        public class LayerChangedEventArgs : EventArgs
        {
            public LayerChangedEventArgs(int prevLayer, int newLayer)
            {
                this.PrevLayer = prevLayer;
                this.NewLayer = newLayer;
            }

            // -1 == Fly
            public int PrevLayer { get; }
            public int NewLayer { get; }
        }

        public class HitEventArgs : EventArgs
        {
            public HitEventArgs()
            {
            }
        }
        #endregion

        #region Enums
        public enum BaseState
        {
            None = -1,
            Regen,
            Idle,
            Hit,
            Died,
            Attack,
        }

        public enum HorizontalState
        {
            Stop,
            MoveL,
            MoveR,
        }

        public enum VerticalState
        {
            Stop,
            Jump,
            Fall,
            Fly,
        }

        public enum ProvokeState
        {
            None,
            Chase,
        }

        public enum StateType
        {
            Base,
            Horizontal,
            Vertical,
            Provoke,
        }

        private enum FlyingState
        {
            Start,
            Idle,
            FlyToTarget,
            NoTarget,
        }

        private enum InitState
        {
            None = 0,
            Random = 1,
            AnimationList = 1 << 1,
            LifeInfo = 1 << 2,
            FlyState = 1 << 3,
            All = Random | AnimationList | LifeInfo | FlyState,
        }
        #endregion
    }
}