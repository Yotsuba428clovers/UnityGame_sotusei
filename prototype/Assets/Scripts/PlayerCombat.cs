using System.Collections.Generic;
using UnityEngine;

// 攻撃の経過フレームが判定・連携・回避の受付を管理する。
[RequireComponent(typeof(PlayerController), typeof(PlayerInputs))]
public class PlayerCombat : MonoBehaviour
{
    enum Move { None, Light1, Light2, Light3, Strong, Branch, ShiftSlash, CounterSlash, Special }
    enum Command { None, Light, Strong, Special }
    enum FxKind { Heavy, Special, Switch, Hit }

    readonly struct Timing
    {
        public readonly float Duration, HitStart, HitEnd, ChainStart, ChainEnd, DodgeStart;
        public Timing(float duration, float hitStart, float hitEnd, float chainStart, float chainEnd, float dodgeStart)
        {
            Duration = duration;
            HitStart = hitStart;
            HitEnd = hitEnd;
            ChainStart = chainStart;
            ChainEnd = chainEnd;
            DodgeStart = dodgeStart;
        }
    }

    static readonly Timing Light1 = new Timing(13, 3, 7, 7, 12, 9);
    static readonly Timing Light2 = new Timing(14, 4, 8, 8, 13, 10);
    static readonly Timing Light3 = new Timing(18, 5, 10, 0, 0, 12);
    static readonly Timing Strong = new Timing(21, 6, 11, 0, 0, 14);
    static readonly Timing ShiftTiming = new Timing(19, 4, 10, 0, 0, 11);
    static readonly Timing CounterTiming = new Timing(20, 3, 10, 0, 0, 12);
    static readonly Timing Special = new Timing(26, 8f, 9f, 0, 0, 26);
    static readonly Timing LightningSpecial = new Timing(34, 24f, 25f, 0, 0, 34);

    public float maxHp = 220f;
    public float maxGauge = 100f;
    public float gaugePerHit = 4f;
    public float damageInvincibility = 0.75f;
    public float lightDamage = 25f;
    public float heavyDamage = 65f;
    public float specialDamage = 160f;
    const float FireSpecialRadius = 10f;
    const float IceSpecialRadius = 8f;
    const float WindSpecialRadius = 7f;
    const float LightningSpecialRange = 7f;
    public Renderer[] swordRenderers;
    public ElementFx[] elementFx;
    public GameObject enemyDeathFx;
    public float fxScale = 1f;
    public Vector3 fxOffset = new Vector3(0f, 1f, 1.2f);
    public Vector3 fxRotation = new Vector3(0f, 0f, 90f);
    public Vector3 specialRotation = new Vector3(0f, 0f, 90f);
    public Vector3 switchRotation = new Vector3(0f, 0f, 90f);

    public Element CurrentElement { get; private set; } = Element.Fire;
    public int ActiveSlot { get; private set; }
    public Element FirstElement { get; private set; }
    public Element SecondElement { get; private set; }
    public Element ReactionOpener { get; private set; }
    public Element ReactionFinisher { get; private set; }
    public float LastReactionAt { get; private set; } = float.NegativeInfinity;
    public float Hp { get; private set; }
    public float Gauge { get; private set; }
    public bool IsDead { get; private set; }
    public float WindBuffRemaining => Mathf.Max(0f, windBuffUntil - Time.time);
    public bool InWindDomain => WindDomainField.IsInside(transform.position);
    public bool HasWindDomain => WindDomainField.HasActive;
    public float WindDomainRemaining => WindDomainField.Remaining;
    public float AttackSpeed => (WindBuffRemaining > 0f ? 1.25f : 1f) * (InWindDomain ? 1.35f : 1f) * PermanentUpgrades.SpeedMultiplier;
    public bool IsAttackPaused => Time.unscaledTime < impactPauseUntil;
    public bool IsUltimateWindup => move == Move.Special && frame < timing.HitStart && !IsDead;
    public float UltimateWindupProgress => timing.HitStart > 0f ? Mathf.Clamp01(frame / timing.HitStart) : 1f;
    public Element UltimateElement => attackElement;
    public Vector3 UltimateOrigin => attackOrigin;
    public Vector3 UltimateForward => attackForward;
    public int LightComboStep => move == Move.Light1 ? 1 : move == Move.Light2 ? 2 : move == Move.Light3 ? 3 : 0;
    public bool IsHeavyMove => move == Move.Strong || move == Move.Branch || move == Move.ShiftSlash || move == Move.CounterSlash;
    public bool IsCounterReady => !IsDead && Time.unscaledTime <= counterWindowUntil && move != Move.Special && move != Move.CounterSlash;
    public bool IsShiftSlashReady => !IsDead && move != Move.Special && move != Move.ShiftSlash && move != Move.CounterSlash &&
        (Time.time <= shiftWindowUntil || (move == Move.Light2 && frame >= Light2.ChainStart) ||
         move == Move.Light3 || ((move == Move.Strong || move == Move.Branch) && frame >= Strong.HitStart));
    public bool IsDodgingNow => controller != null && controller.IsDodging;
    public bool DodgeReadyNow => controller == null || controller.DodgeReady;
    public float LastLightAt { get; private set; } = float.NegativeInfinity;
    public float LastHeavyAt { get; private set; } = float.NegativeInfinity;
    public float LastSwitchAt { get; private set; } = float.NegativeInfinity;
    public float LastShiftSlashAt { get; private set; } = float.NegativeInfinity;
    public float LastCounterAt { get; private set; } = float.NegativeInfinity;
    public float LastSpecialAt { get; private set; } = float.NegativeInfinity;
    public int TutorialLightHits { get; private set; }
    public int TutorialHeavyHits { get; private set; }

    public void FillGaugeForTutorial() => Gauge = maxGauge;
    public void ResetTutorialCounters() { TutorialLightHits = 0; TutorialHeavyHits = 0; }

    PlayerController controller;
    PlayerInputs input;
    Animator anim;
    AttackPose pose;
    SquashStretch squash;
    SwordRibbonTrail swordTrail;
    int comboLayer = -1, activeComboClip;
    static readonly int[] ComboStates = {
        0, Animator.StringToHash("Sword Combo.Cross Cut"), Animator.StringToHash("Sword Combo.Return Cut"),
        Animator.StringToHash("Sword Combo.Rising Cut"), Animator.StringToHash("Sword Combo.Element Cleave")
    };
    static readonly int[] ComboPhases = {
        0, Animator.StringToHash("SwordPhase1"), Animator.StringToHash("SwordPhase2"),
        Animator.StringToHash("SwordPhase3"), Animator.StringToHash("SwordPhase4")
    };
    Move move;
    Timing timing;
    Element attackElement;
    Command queued;
    int queuedShiftSlot = -1;
    float queueUntil, shiftQueueUntil, frame, speed, invincibleUntil, windBuffUntil, impactPauseUntil, shiftWindowUntil;
    float counterWindowUntil, lastJustDodgeStarted = -100f;
    int hits;
    Vector3 attackOrigin, attackForward;
    readonly List<Enemy> candidates = new List<Enemy>(20);
    readonly HashSet<Enemy> hitSet = new HashSet<Enemy>();

    void Awake()
    {
        controller = GetComponent<PlayerController>();
        input = GetComponent<PlayerInputs>();
        BattleLoadout.GetForScene(gameObject.scene.name, out var first, out var second);
        FirstElement = first;
        SecondElement = second;
        CurrentElement = first;

        // 魔剣強化（恒久アップグレード）を初期ステータスへ反映
        maxHp += PermanentUpgrades.BonusMaxHp;
        float atkMul = PermanentUpgrades.AttackMultiplier;
        lightDamage *= atkMul;
        heavyDamage *= atkMul;
        specialDamage *= atkMul;
        gaugePerHit *= PermanentUpgrades.GaugeMultiplier;

        Hp = maxHp;
    }

    void Start()
    {
        anim = GetComponentInChildren<Animator>();
        if (anim != null) anim.applyRootMotion = false;
        if (anim != null && anim.runtimeAnimatorController != null && anim.isHuman)
            comboLayer = anim.GetLayerIndex("Sword Combo");
        pose = new AttackPose(transform, anim, swordRenderers);
        squash = SquashStretch.Attach(gameObject, anim != null ? anim.transform : transform);
        swordTrail = CustomCombatVfx.AttachSwordTrail(swordRenderers);
        foreach (var source in GetComponentsInChildren<AudioSource>())
            source.gameObject.AddComponent<AudioVolumeChannel>().Configure(source, AudioVolumeChannel.Bus.Voice);
        ApplySwordColor();
    }

    void Update()
    {
        pose?.Restore();
        UpdateAttack();
        if (!IsDead && InWindDomain && !SettingsMenu.BlocksGameplay &&
            (GameManager.Instance == null || GameManager.Instance.State == GameManager.GameState.Playing))
        {
            RestoreHealth(6f * Time.deltaTime);
        }
        if (anim != null && !IsDead)
            anim.speed = IsAttackPaused ? 0f : 1f;
        if (swordTrail != null)
        {
            bool trailActive = !IsDead && move != Move.None && frame >= timing.HitStart - 1.5f && frame <= timing.HitEnd + 3.5f;
            Color trailCol = move == Move.CounterSlash ? Color.Lerp(ElementUtil.GetColor(attackElement), Color.white, .22f)
                : IsLight ? Color.Lerp(ElementUtil.GetColor(CurrentElement), Color.white, .34f) : ElementUtil.GetColor(attackElement);
            swordTrail.SetState(trailActive, trailCol, !IsLight || move == Move.Light3);
        }
        SampleComboClip();
    }

    void SampleComboClip()
    {
        if (comboLayer < 0) return;
        int clip = move == Move.Branch ? 4 : LightComboStep;
        if (IsDead || controller.IsDodging || controller.IsStaggered) clip = 0;
        if (clip == 0)
        {
            if (activeComboClip != 0) anim.SetLayerWeight(comboLayer, 0f);
            activeComboClip = 0;
            return;
        }
        float progress = Mathf.Clamp01(frame / timing.Duration);
        anim.SetFloat(ComboPhases[clip], progress);
        if (clip != activeComboClip)
        {
            // Each state owns its playback time. The outgoing clip keeps its last
            // pose while the next blends in, including during a contact pause.
            if (activeComboClip == 0) anim.Play(ComboStates[clip], comboLayer, 0f);
            else anim.CrossFadeInFixedTime(ComboStates[clip], .055f, comboLayer);
            activeComboClip = clip;
        }
        float enter = clip == 1 ? Mathf.SmoothStep(0f, 1f, progress / .14f) : 1f;
        float exit = Mathf.SmoothStep(0f, 1f, (1f - progress) / .25f);
        anim.SetLayerWeight(comboLayer, enter * exit);
    }

    void UpdateAttack()
    {
        if (SettingsMenu.BlocksGameplay || IsDead || controller.IsStaggered ||
            (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing))
        {
            queued = Command.None;
            return;
        }

        bool canReadInput = Application.isFocused;
        int elementStep = canReadInput ? input.ElementStep : 0;
        if (elementStep != 0)
        {
            int requestedSlot = elementStep > 0 ? 1 : 0;
            if (IsShiftSlashReady)
            {
                TriggerShiftSlash(requestedSlot);
                return;
            }
            // 通常1〜2段目中に少し早く押した場合は0.25秒だけ先行入力を保持し、〆タイミングで確実に特殊切替斬りを発動
            if (move == Move.Light1 || move == Move.Light2)
            {
                queuedShiftSlot = requestedSlot;
                shiftQueueUntil = Time.time + .28f;
            }
            else if (ActiveSlot != requestedSlot)
            {
                ActiveSlot = requestedSlot;
                CurrentElement = ActiveSlot == 0 ? FirstElement : SecondElement;
                LastSwitchAt = Time.unscaledTime;
                if (move == Move.None) ApplySwordColor();
                PlayEffect(FxKind.Switch, CurrentElement, transform.position, transform.forward);
            }
        }
        if (queuedShiftSlot >= 0)
        {
            if (Time.time > shiftQueueUntil) queuedShiftSlot = -1;
            else if (IsShiftSlashReady)
            {
                int slot = queuedShiftSlot;
                queuedShiftSlot = -1;
                TriggerShiftSlash(slot);
                return;
            }
        }

        Command command = !canReadInput ? Command.None :
            input.Heavy ? Command.Strong : input.Attack ? Command.Light :
            input.Special ? Command.Special : Command.None;

        // ジャスト回避直後のカウンター受付中に通常/強攻撃を押すと、回避中でも即座にカウンター反撃へ移行
        if (IsCounterReady && (command == Command.Light || command == Command.Strong))
        {
            TriggerCounterSlash();
            return;
        }

        if (controller.IsDodging || (input.Dodge && controller.DodgeReady && CanDodge))
            return;

        if (move == Move.None)
        {
            if (command == Command.Light) Begin(Move.Light1);
            else if (command == Command.Strong) Begin(Move.Strong);
            else if (command == Command.Special && Gauge >= maxGauge) Begin(Move.Special);
            return;
        }

        float previousFrame = frame;
        if (!IsAttackPaused) frame += Time.deltaTime * 30f * speed;
        bool chainInput = (move == Move.Light1 && command == Command.Light) ||
            (move == Move.Light2 && (command == Command.Light || command == Command.Strong));
        if (Time.time > queueUntil) queued = Command.None;
        if (chainInput && previousFrame < timing.ChainEnd && (queued != Command.Strong || command == Command.Strong))
        {
            queued = command;
            queueUntil = Time.time + .27f;
        }

        if (frame > previousFrame && previousFrame < timing.HitEnd && frame >= timing.HitStart)
        {
            if (previousFrame < timing.HitStart)
                BeginImpact();
            ResolveImpact();
        }

        if (queued != Command.None && frame >= timing.ChainStart && previousFrame < timing.ChainEnd)
        {
            Move next = move == Move.Light1 ? Move.Light2 : queued == Command.Strong ? Move.Branch : Move.Light3;
            Begin(next);
        }
        else if (frame >= timing.Duration)
        {
            FinishAttack();
        }
    }

    void LateUpdate()
    {
        if (controller.IsDodging)
        {
            pose?.Dodge(controller.DodgeProgress);
            return;
        }
        if (move == Move.None || IsDead)
        {
            pose?.Rest();
            return;
        }
        pose?.Apply(frame / timing.Duration, timing.HitStart / timing.Duration, attackForward,
            move == Move.Light2, move == Move.Light3, IsHeavyMove, move == Move.Special,
            IsLight ? Color.Lerp(ElementUtil.GetColor(CurrentElement), Color.white, .34f) : ElementUtil.GetColor(attackElement));
    }

    void TriggerCounterSlash()
    {
        counterWindowUntil = 0f;
        LastCounterAt = Time.unscaledTime;
        // 最も近い敵の方へ自動的に向き直って踏み込む
        Enemy nearest = null;
        float best = 9f * 9f;
        foreach (var enemy in Enemy.All)
        {
            if (enemy == null || enemy.IsDead) continue;
            float d2 = FlatDistanceSquared(transform.position, enemy.transform.position);
            if (d2 < best) { best = d2; nearest = enemy; }
        }
        if (nearest != null)
        {
            Vector3 toEnemy = Vector3.ProjectOnPlane(nearest.transform.position - transform.position, Vector3.up);
            if (toEnemy.sqrMagnitude > .01f) controller.FaceDirection(toEnemy.normalized);
        }
        invincibleUntil = Mathf.Max(invincibleUntil, Time.time + .42f);
        Begin(Move.CounterSlash);
    }

    void TriggerShiftSlash(int requestedSlot)
    {
        int targetSlot = requestedSlot != ActiveSlot ? requestedSlot : 1 - ActiveSlot;
        ActiveSlot = targetSlot;
        CurrentElement = ActiveSlot == 0 ? FirstElement : SecondElement;
        LastSwitchAt = Time.unscaledTime;
        LastShiftSlashAt = Time.unscaledTime;
        shiftWindowUntil = 0f;
        ApplySwordColor();
        PlayEffect(FxKind.Switch, CurrentElement, transform.position, transform.forward);
        Begin(Move.ShiftSlash);
    }

    void Begin(Move next)
    {
        pose?.BeginSwing(move == Move.Light1 && next == Move.Light2 ||
            move == Move.Light2 && (next == Move.Light3 || next == Move.Branch));
        FinishAttack();
        move = next;
        if (next == Move.Light1 || next == Move.Light2 || next == Move.Light3) LastLightAt = Time.unscaledTime;
        else if (next == Move.Strong || next == Move.Branch || next == Move.ShiftSlash || next == Move.CounterSlash) LastHeavyAt = Time.unscaledTime;
        else if (next == Move.Special) LastSpecialAt = Time.unscaledTime;
        attackElement = CurrentElement;
        timing = next == Move.Light1 ? Light1 : next == Move.Light2 ? Light2 :
            next == Move.Light3 ? Light3 : next == Move.ShiftSlash ? ShiftTiming :
            next == Move.CounterSlash ? CounterTiming :
            next == Move.Special ? (attackElement == Element.Lightning ? LightningSpecial : Special) : Strong;
        speed = IsLight ? AttackSpeed : 1f;
        Vector3 direction = controller.InputDirection();
        if (next != Move.CounterSlash) controller.FaceDirection(direction);
        attackForward = transform.forward;
        frame = 0f;
        hits = 0;
        hitSet.Clear();

        if (next == Move.Light2) controller.StepForward(.95f);
        else if (next == Move.ShiftSlash) controller.StepForward(1.45f);
        else if (next == Move.CounterSlash) controller.StepForward(1.95f);
        if (next == Move.Strong || next == Move.Branch || next == Move.Light3 || next == Move.ShiftSlash || next == Move.CounterSlash)
            squash?.Squash(.12f);
        attackOrigin = transform.position;
        float duration = timing.Duration / (30f * speed);
        if (next == Move.Light3 || next == Move.Branch || next == Move.Strong || next == Move.CounterSlash)
            shiftWindowUntil = Time.time + duration + .85f;
        else if (next == Move.ShiftSlash || next == Move.Special)
            shiftWindowUntil = 0f;
        controller.SlowFor(duration + (IsLight || next == Move.Special ? 0f : .04f),
            next == Move.Special ? 0f : .18f);
        if (next != Move.Special) return;

        Gauge = 0f;
        invincibleUntil = Mathf.Max(invincibleUntil, duration + Time.time + .4f);
        CombatPresentation.Special(this, attackElement, attackOrigin);
        // 雷ULTはカットイン中に瞬間移動・モーションブラー範囲斬撃を連続実行する
        if (attackElement == Element.Lightning)
            LightningBlinkBlitz.Run(this, attackOrigin, attackForward, specialDamage);
    }

    // 指定属性の必殺技を即時発動（テスト・演出検証および将来の演出フック用）
    public void CastSpecialElement(Element elem)
    {
        if (IsDead) return;
        CurrentElement = elem;
        ApplySwordColor();
        Gauge = maxGauge;
        Begin(Move.Special);
    }

    bool IsLight => move == Move.Light1 || move == Move.Light2 || move == Move.Light3;
    bool CanDodge => move == Move.None || frame >= timing.DodgeStart;

    public bool TryCancelForDodge()
    {
        if (!CanDodge || IsDead) return false;
        FinishAttack();
        return true;
    }

    void FinishAttack()
    {
        if (move != Move.None) controller.SlowFor(0f, 1f);
        move = Move.None;
        impactPauseUntil = 0f;
        if (anim != null && !IsDead) anim.speed = 1f;
        queued = Command.None;
        ApplySwordColor();
    }

    void BeginImpact()
    {
        Vector3 center = transform.position;
        if (move == Move.Special)
        {
            if (attackElement == Element.Ice)
            {
                // 氷ULT：前方に冷気霧の属性弾を発射
                FrostMistOrb.Spawn(this, attackOrigin, attackForward, specialDamage);
                squash?.Stretch(.20f, 3f);
                CameraFollow.ShakeDirectional(attackForward, .30f, .20f);
                Rumble.Play(.48f, .62f, .20f);
                return;
            }
            if (attackElement == Element.Lightning)
            {
                // 雷ULT：カットイン内の瞬間移動範囲連撃を締める終劇雷撃
                GetComponent<LightningBlinkBlitz>()?.FinishFinalJudgment();
                squash?.Stretch(.24f, 3f);
                return;
            }
            if (attackElement == Element.Wind)
            {
                // 風ULT：エメラルドの風領域を展開し、エリア内の自己強化を発動
                WindDomainField.Deploy(attackOrigin, this, 10f, 8.5f);
                windBuffUntil = Time.time + 5f;
                PlayEffect(FxKind.Special, attackElement, attackOrigin, attackForward);
                squash?.Stretch(.22f, 3f);
                CameraFollow.ShakeDirectional(attackForward, .38f, .26f);
                Rumble.Play(.55f, .68f, .24f);
                return;
            }

            // 炎ULT：従来の紅蓮カットインそのまま＋炸裂はAAA複合フレアバースト
            center = attackOrigin;
            PlayEffect(FxKind.Special, attackElement, center, attackForward);
            CombatPresentation.FireUltImpact(center, attackForward);
            squash?.Stretch(.22f, 3f);
            CameraFollow.ShakeDirectional(attackForward, .40f, .28f);
            Rumble.Play(.6f, .7f, .24f);
            return;
        }

        CombatPresentation.Sound(0, center);
        if (move == Move.CounterSlash)
        {
            squash?.Stretch(.22f, 3.5f);
            CombatPresentation.CounterSlashImpact(center, attackForward, attackElement);
            return;
        }
        if (move == Move.ShiftSlash)
        {
            squash?.Stretch(.18f, 3f);
            CombatPresentation.ShiftSlashImpact(center, attackForward, attackElement);
            return;
        }
        if (IsLight)
        {
            squash?.Stretch(move == Move.Light3 ? .16f : .08f, 2f);
            CombatPresentation.PlayLightSlashFx(center, attackForward, LightComboStep, CurrentElement);
            return;
        }
        squash?.Stretch(move == Move.Branch ? .18f : .14f, 2.5f);
        // 強攻撃の斬撃は剣軌道・サイズ適正化済みの CombatPresentation.PlayElementSlashFx に1本化（重複＆巨大化を防止）
        CombatPresentation.PlayElementSlashFx(center, attackForward, attackElement, move == Move.Branch);
    }

    void ResolveImpact()
    {
        candidates.Clear();
        candidates.AddRange(Enemy.All);
        Vector3 source = move == Move.Special ? attackOrigin : transform.position;
        if (move == Move.CounterSlash)
        {
            // ジャスト回避直後の高速反撃：周囲360°へ特大の属性カウンター斬撃を叩き込む
            const float counterRadius = 5.8f;
            foreach (var enemy in candidates)
            {
                if (!CanHit(enemy)) continue;
                Vector3 target = enemy.AttackTargetFrom(source);
                if (FlatDistanceSquared(source, target) > counterRadius * counterRadius || !ArenaGeometry.ClearPath(source, target)) continue;
                Hit(enemy, heavyDamage * 1.65f, attackElement, AwayFrom(enemy, source) * 3.8f);
                if (enemy.isBoss) enemy.DamageBreak(45f);
                else enemy.Interrupt(.65f);
            }
            return;
        }
        if (move == Move.ShiftSlash)
        {
            // 特殊切替攻撃（シフトスラッシュ）：周囲360°を新属性で薙ぎ払い、即座に属性反応・刻印を起こす
            const float shiftRadius = 5.4f;
            foreach (var enemy in candidates)
            {
                if (!CanHit(enemy)) continue;
                Vector3 target = enemy.AttackTargetFrom(source);
                if (FlatDistanceSquared(source, target) > shiftRadius * shiftRadius || !ArenaGeometry.ClearPath(source, target)) continue;
                Hit(enemy, heavyDamage * 1.15f, attackElement, AwayFrom(enemy, source) * 2.8f);
                if (!enemy.isBoss) enemy.Interrupt(.40f);
            }
            return;
        }
        if (IsLight)
        {
            float range = move == Move.Light3 ? 5.1f : 4f;
            float angle = move == Move.Light3 ? 145f : 175f;
            foreach (var enemy in candidates)
            {
                if (!CanHit(enemy)) continue;
                Vector3 target = enemy.AttackTargetFrom(source);
                if (!InSector(target, source, range, angle) || !ArenaGeometry.ClearPath(source, target)) continue;
                bool launch = move == Move.Light3;
                float push = launch ? 2.45f : move == Move.Light2 ? .95f : .60f;
                Hit(enemy, lightDamage * (launch ? 1.65f : 1f), null,
                    AwayFrom(enemy, source) * push);
                if (launch) enemy.Launch(1.35f);
                else if (!enemy.isBoss) enemy.Interrupt(.22f);
            }
            return;
        }

        if (move == Move.Special)
        {
            if (attackElement == Element.Ice || attackElement == Element.Lightning)
                return;
            if (attackElement == Element.Wind)
            {
                // 風ULT展開時の全方位薙ぎ払い＆中央への軽い引き寄せ
                const float domainRadius = 8.5f;
                foreach (var enemy in candidates)
                {
                    if (!CanHit(enemy)) continue;
                    Vector3 target = enemy.AttackTargetFrom(source);
                    if (FlatDistanceSquared(source, target) > domainRadius * domainRadius || !ArenaGeometry.ClearPath(source, target)) continue;
                    Hit(enemy, specialDamage * .70f, Element.Wind, Vector3.zero);
                    enemy.PullToward(source, 3.8f);
                }
                return;
            }
        }

        if (attackElement == Element.Lightning)
        {
            ChainLightning(source);
            return;
        }

        bool special = move == Move.Special;
        bool branch = move == Move.Branch;
        Vector3 focus = ForwardFocus(source, special || branch ? 3f : 1.8f);
        foreach (var enemy in candidates)
        {
            if (!CanHit(enemy)) continue;
            Vector3 target = enemy.AttackTargetFrom(source);
            if (FlatDistanceSquared(source, target) > 100f || !ArenaGeometry.ClearPath(source, target)) continue;
            switch (attackElement)
            {
                case Element.Fire:
                    Vector3 blastTarget = branch ? enemy.AttackTargetFrom(focus) : target;
                    bool blast = branch && FlatDistanceSquared(blastTarget, focus) <= 2.2f * 2.2f &&
                        ArenaGeometry.ClearPath(focus, blastTarget);
                    if (!blast && !InSector(target, source, special ? FireSpecialRadius : 5f, special ? 360f : 155f)) continue;
                    Hit(enemy, special ? specialDamage : heavyDamage * (branch ? 1.25f : 1f),
                        Element.Fire, AwayFrom(enemy, blast ? focus : source) * (special ? 5f : branch ? 3.5f : 1.6f));
                    if (!enemy.isBoss) enemy.Interrupt(special || branch ? .45f : .22f);
                    break;
                case Element.Wind:
                    float radius = special ? WindSpecialRadius : branch ? 4.5f : 3.1f;
                    Vector3 windTarget = enemy.AttackTargetFrom(focus);
                    if (FlatDistanceSquared(windTarget, focus) > radius * radius ||
                        !ArenaGeometry.ClearPath(focus, windTarget)) continue;
                    Hit(enemy, special ? heavyDamage : heavyDamage * .65f, Element.Wind, Vector3.zero);
                    enemy.PullToward(focus, special ? 4f : branch ? 2.5f : 1.2f);
                    break;
                case Element.Ice:
                    Vector3 offset = target - source;
                    float forward = Vector3.Dot(offset, attackForward);
                    float lateral = Vector3.Dot(offset, Vector3.Cross(Vector3.up, attackForward));
                    bool inRange = branch ? forward >= 0f && forward <= 5f && Mathf.Abs(lateral) <= 1.4f :
                        InSector(target, source, special ? IceSpecialRadius : 4.1f, special ? 100f : 150f);
                    if (!inRange) continue;
                    Hit(enemy, heavyDamage * (special ? .65f : .60f), Element.Ice, Vector3.zero);
                    if (branch || special) enemy.Freeze(special ? 2f : 1.5f);
                    break;
            }
        }
    }

    void ChainLightning(Vector3 source)
    {
        if (hits > 0) return;
        bool special = move == Move.Special;
        Enemy current = NearestTarget(source, special ? LightningSpecialRange : 5f, true);
        int remaining = special ? 12 : move == Move.Branch ? 6 : 3;
        Vector3 previous = source;
        int lanceCount = 0;
        while (current != null && remaining-- > 0)
        {
            Vector3 point = current.AttackTargetFrom(previous);
            CombatPresentation.LightningArc(previous + Vector3.up, point + Vector3.up, ElementUtil.GetColor(Element.Lightning));
            if (lanceCount < (move == Move.Branch ? 3 : 2))
            {
                CustomCombatVfx.SpawnThunderLance(current.transform.position, lanceCount == 0 ? .85f : .65f, .64f, 16f);
                lanceCount++;
            }
            Hit(current, special ? specialDamage : heavyDamage * (hits == 0 ? 1f : .75f), Element.Lightning, Vector3.zero);
            previous = point;
            current = NearestTarget(point, 3.6f, false);
        }
    }

    Enemy NearestTarget(Vector3 origin, float range, bool first)
    {
        Enemy nearest = null;
        float nearestDistance = range * range;
        foreach (var enemy in candidates)
        {
            if (!CanHit(enemy)) continue;
            Vector3 target = enemy.AttackTargetFrom(origin);
            if (first && !InSector(target, origin, range, 120f)) continue;
            float distance = FlatDistanceSquared(origin, target);
            if (distance > nearestDistance || (nearest != null &&
                Mathf.Approximately(distance, nearestDistance) && enemy.GetInstanceID() >= nearest.GetInstanceID())) continue;
            if (!ArenaGeometry.ClearPath(origin, target)) continue;
            nearest = enemy;
            nearestDistance = distance;
        }
        return nearest;
    }

    bool CanHit(Enemy enemy) => enemy != null && !enemy.IsDead && !hitSet.Contains(enemy);

    Vector3 ForwardFocus(Vector3 source, float distance)
    {
        float clear = ArenaGeometry.ClearDistance(source + Vector3.up * .8f, attackForward, distance, .15f);
        return source + attackForward * Mathf.Max(0f, clear - (clear < distance ? .12f : 0f));
    }

    bool InSector(Vector3 target, Vector3 origin, float range, float angle)
    {
        Vector3 offset = target - origin;
        offset.y = 0f;
        float distance = offset.sqrMagnitude;
        return distance <= range * range && (angle >= 360f || distance < .01f ||
            Vector3.Dot(attackForward, offset) >= Mathf.Sqrt(distance) * Mathf.Cos(angle * .5f * Mathf.Deg2Rad));
    }

    static float FlatDistanceSquared(Vector3 from, Vector3 to)
    {
        Vector3 offset = to - from;
        return offset.x * offset.x + offset.z * offset.z;
    }

    static Vector3 AwayFrom(Enemy enemy, Vector3 origin) =>
        Vector3.ProjectOnPlane(enemy.transform.position - origin, Vector3.up).normalized;

    void Hit(Enemy enemy, float damage, Element? element, Vector3 knockback)
    {
        if (!hitSet.Add(enemy)) return;
        // 風領域エリア内では自己強化バフにより全攻撃ダメージ+35%、ゲージ回収+25%
        if (InWindDomain) damage *= 1.35f;
        Vector3 hitPosition = enemy.AttackTargetFrom(transform.position) + Vector3.up * .9f;
        Element displayElem = element ?? CurrentElement;
        bool accepted = element.HasValue
            ? enemy.ApplyElementHit(element.Value, damage, knockback, this, move == Move.Special)
            : enemy.TakeHit(damage, null, knockback, CurrentElement, DamagePopup.DamageKind.Light);
        if (!accepted) return;
        if (enemy.isBoss && !enemy.IsDead && !IsLight && !enemy.IsBroken)
            enemy.DamageBreak(move == Move.Special ? 45f : 25f);
        bool first = hits == 0;
        hits++;
        if (IsLight) TutorialLightHits++;
        else if (move == Move.Strong || move == Move.Branch || move == Move.ShiftSlash || move == Move.CounterSlash) TutorialHeavyHits++;
        float gaugeMul = InWindDomain ? 1.25f : 1f;
        if (move != Move.Special && (hits <= 6 || enemy.isBoss)) AddGauge((enemy.isBoss ? gaugePerHit * 2f : gaugePerHit) * gaugeMul);
        GameManager.Instance?.AddCombo(1);

        bool special = move == Move.Special;
        bool finisher = move == Move.Light3;
        bool heavy = !IsLight || finisher;
        if (hits <= 8)
        {
            // One prominent burst per move; the rest use small contact flashes.
            bool accent = first && (heavy || enemy.IsDead);
            float scale = accent ? (special ? .95f : .72f) : heavy ? .62f : .48f;
            CombatPresentation.StrikeImpact(hitPosition, element, accent, scale,
                GetFx(FxKind.Hit, displayElem), displayElem);
            if (enemy.WardRemaining == 0)
            {
                Vector3 strikeDirection = Vector3.ProjectOnPlane(hitPosition - transform.position, Vector3.up);
                // Ordinary attack targets are at the body's centre. Bring the glint up to the visible armour.
                var view = Camera.main;
                Vector3 contact = view && !enemy.isBoss ? hitPosition + (view.transform.position - hitPosition).normalized *
                    Mathf.Clamp(enemy.Radius, .18f, .7f) : hitPosition;
                BladeContactSparks.Play(contact, strikeDirection.sqrMagnitude > .001f ? strikeDirection : attackForward,
                    displayElem, accent, scale);
            }
        }

        if (first)
        {
            CombatPresentation.StrikeSound(heavy || enemy.IsDead, heavy ? .98f : .74f);
            if (!special)
            {
                // 攻撃種別ごとのメリハリある Hit Stop・方向性Screen Shake・FOVパンチ
                bool isCounter = move == Move.CounterSlash;
                bool isShift = move == Move.ShiftSlash;
                float pause = isCounter ? .105f : isShift ? .082f : heavy ? .068f : finisher ? .062f : enemy.IsDead ? .045f : .032f;
                impactPauseUntil = Time.unscaledTime + pause;
                if (isCounter)
                {
                    CameraFollow.Punch(4.0f, .26f);
                    CameraFollow.ShakeDirectional(attackForward, .36f, .22f);
                }
                else if (isShift)
                {
                    CameraFollow.Punch(3.0f, .22f);
                    CameraFollow.ShakeDirectional(attackForward, .30f, .18f);
                }
                else if (heavy)
                {
                    CameraFollow.Punch(finisher ? 1.8f : 2.3f, .18f);
                    CameraFollow.ShakeDirectional(attackForward, finisher ? .22f : .27f, .16f);
                }
                else
                {
                    CameraFollow.ShakeDirectional(attackForward, .085f, .09f);
                }
                Rumble.Play(isCounter ? .32f : .14f, isCounter ? .78f : (heavy ? .58f : .26f), isCounter ? .14f : .09f);
            }
        }
        else if (hits == 4 && !special)
        {
            CameraFollow.ShakeDirectional(attackForward, heavy ? .26f : .14f, .13f);
            CombatPresentation.StrikeSound(true, .30f);
        }
        if (IsAttackPaused) enemy.PauseOnHit(impactPauseUntil);
    }

    public void TakeDamage(float damage)
    {
        if (SettingsMenu.BlocksGameplay || IsDead || damage <= 0f || Time.time < invincibleUntil ||
            (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing)) return;
        if (controller.IsDodging)
        {
            if (Time.time - controller.DodgeStarted <= .24f && lastJustDodgeStarted != controller.DodgeStarted)
            {
                lastJustDodgeStarted = controller.DodgeStarted;
                counterWindowUntil = Time.unscaledTime + 1.35f;
                AddGauge(14f);
                GameManager.Instance?.RecordPerfectDodge();
                GetComponent<PlayerBuild>()?.JustDodge(controller.DodgeStarted);
                CombatPresentation.JustDodge(transform.position, CurrentElement);
            }
            return;
        }

        FinishAttack();
        if (BattleLoadout.IsTutorial)
        {
            // チュートリアル中は戦闘不能にならず安全に回避・反撃練習できる
            Hp = Mathf.Max(maxHp * .30f, Hp - damage * .35f);
        }
        else
        {
            Hp = Mathf.Max(0f, Hp - damage);
        }
        GameManager.Instance?.RecordPlayerDamage(damage);
        invincibleUntil = Time.time + damageInvincibility;
        squash?.Squash(.24f, 3f);
        CombatPresentation.PlayerDamage();
        CameraFollow.Shake(.32f, .22f);
        if (Hp <= 0f)
        {
            IsDead = true;
            controller.EndBattle();
            AnimHelper.Trigger(anim, "Die");
            GameManager.Instance?.GameOver();
            return;
        }

        controller.StaggerFor(.2f);
        if (anim != null && anim.HasState(0, Animator.StringToHash("Base Layer.Damage")))
            anim.CrossFadeInFixedTime("Base Layer.Damage", .04f, 0);
    }

    public void EndCombat()
    {
        FinishAttack();
        controller.EndBattle();
    }

    public void CelebrateVictory()
    {
        EndCombat();
        if (anim == null) return;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (anim.HasState(0, Animator.StringToHash("Base Layer.Win")))
            anim.CrossFadeInFixedTime("Base Layer.Win", .15f, 0, 0f);
    }

    public void ResetRunResources()
    {
        WindDomainField.ClearActive();
        Hp = maxHp;
        Gauge = 0f;
        windBuffUntil = 0f;
        ActiveSlot = 0;
        CurrentElement = FirstElement;
        LastReactionAt = float.NegativeInfinity;
        ApplySwordColor();
    }

    public void RecordReaction(Element opener, Element finisher)
    {
        ReactionOpener = opener;
        ReactionFinisher = finisher;
        LastReactionAt = Time.time;
    }

    public void GainTailwind(float duration)
    {
        windBuffUntil = Mathf.Max(windBuffUntil, Time.time + duration);
    }

    public void RestoreHealth(float amount) { if (!IsDead && amount > 0f) Hp = Mathf.Min(maxHp, Hp + amount); }
    public void AddGauge(float amount) { if (!IsDead) Gauge = Mathf.Clamp(Gauge + amount, 0f, maxGauge); }

    public void ApplySwordColor()
    {
        if (swordRenderers == null) return;
        Color color = ElementUtil.GetColor(move == Move.None ? CurrentElement : attackElement);
        foreach (var renderer in swordRenderers)
        {
            if (renderer == null) continue;
            Material material = renderer.material;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 2f);
            }
        }
    }

    GameObject GetFx(FxKind kind, Element element)
    {
        int index = (int)element;
        if (elementFx == null || index >= elementFx.Length || elementFx[index] == null) return null;
        ElementFx effects = elementFx[index];
        switch (kind)
        {
            case FxKind.Heavy: return effects.heavy != null ? effects.heavy : effects.slash;
            case FxKind.Special: return effects.special != null ? effects.special : effects.heavy;
            case FxKind.Switch: return effects.switchFx;
            default: return effects.hit;
        }
    }

    void PlayEffect(FxKind kind, Element element, Vector3 center, Vector3 forward)
    {
        GameObject prefab = GetFx(kind, element);
        if (prefab == null) return;
        Quaternion facing = Quaternion.LookRotation(forward);
        Vector3 offset = kind == FxKind.Heavy ? facing * fxOffset : Vector3.up * .25f;
        // シーンの fxScale=3 で視界を塞がないよう適正スケールへ正規化
        float normalizedScale = Mathf.Clamp(fxScale * .38f, .75f, 1.15f);
        Quaternion rot = kind == FxKind.Special ? facing : kind == FxKind.Switch ? facing : facing * Quaternion.Euler(90f, 0f, 0f);
        Fx.Play(prefab, center + offset, rot, normalizedScale, .90f);
    }
}
