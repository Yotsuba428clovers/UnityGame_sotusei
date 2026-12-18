using UnityEngine;

// 通常戦（4ウェーブ＋ボス）およびエンドレスモード（プレイヤー周囲360°からの無限スポーン）を管理する
public class EnemySpawner : MonoBehaviour
{
    public const int WaveCount = 4;
    public const int EnemiesPerWave = GameManager.KillGoal / WaveCount;
    public const int KillsPerEndlessPhase = 20;

    public Transform player;
    public GameObject enemyPrefab;
    public GameObject slimePrefab;
    public GameObject wolfPrefab;
    public GameObject bossPrefab;
    public int Wave { get; private set; }
    public bool IsEndless { get; private set; }
    public int EndlessPhase { get; private set; } = 1;

    bool stormCourt;
    int openingReads;

    // Give the first three ordinary Meadow warnings their own space. The same
    // group shares this budget, independent of how many enemies are still alive.
    internal bool ReserveOpeningRead()
    {
        if (Wave != 1 || openingReads >= 3) return false;
        openingReads++;
        return true;
    }

    const int Columns = 5;
    Vector3 stageOrigin;
    Quaternion stageRotation;
    float ordinaryHeight;
    float nextWaveAt = -1f;
    bool bossReleased;

    // エンドレス用の出現管理
    float lastEndlessSpawnAt, nextEndlessSpawnAt;
    int endlessSpawnCounter;
    int lastEndlessBossPhase;

    void Start()
    {
        if (player == null) return;
        if (slimePrefab == null) slimePrefab = Resources.Load<GameObject>("Slime_Prefab");
        if (wolfPrefab == null) wolfPrefab = Resources.Load<GameObject>("Wolf_Prefab");
        stormCourt = BattleLoadout.StageForScene(gameObject.scene.name) == BattleStage.Storm;
        IsEndless = BattleLoadout.IsEndless;
        stageOrigin = player.position;
        stageRotation = Quaternion.Euler(0f, player.eulerAngles.y, 0f);
        ordinaryHeight = BodyHeight(player, 1.65f);

        if (BattleLoadout.IsTutorial)
        {
            Wave = 1;
            var gm = GameManager.Instance;
            if (gm != null && gm.GetComponent<TutorialManager>() == null)
                gm.gameObject.AddComponent<TutorialManager>();
            return;
        }

        if (IsEndless)
            StartEndless();
        else
            SpawnWave();
    }

    void StartEndless()
    {
        Wave = 1;
        EndlessPhase = 1;
        lastEndlessBossPhase = 0;
        GameManager.Instance?.ShowBanner(UiLanguage.Pick("∞ エンドレス開始", "∞ ENDLESS START"), 1.35f);
        HUD.ShowTacticalGuide(
            "全方向から敵が出現。倒し続けてハイスコアを狙え",
            "Enemies surround you. Keep fighting for a high score.",
            6.5f);
        SpawnRingAroundPlayer(12, 0);
        lastEndlessSpawnAt = Time.time;
        nextEndlessSpawnAt = lastEndlessSpawnAt + 2.2f;
    }

    void Update()
    {
        var game = GameManager.Instance;
        if (player == null || game == null || game.State != GameManager.GameState.Playing || SettingsMenu.BlocksGameplay)
            return;

        if (BattleLoadout.IsTutorial) return;

        if (IsEndless)
        {
            UpdateEndless(game);
            return;
        }

        if (bossReleased || game.Kills < Wave * EnemiesPerWave) return;

        if (nextWaveAt < 0f) nextWaveAt = Time.time + .55f;
        if (Time.time < nextWaveAt) return;
        nextWaveAt = -1f;
        if (Wave < WaveCount) SpawnWave();
        else SpawnBoss();
    }

    void UpdateEndless(GameManager game)
    {
        int newPhase = 1 + game.Kills / KillsPerEndlessPhase;
        if (newPhase > EndlessPhase)
        {
            EndlessPhase = newPhase;
            Wave = EndlessPhase;
            GameManager.Instance?.ShowBanner($"ENDLESS  PHASE {EndlessPhase}", 1.25f);
            if (EndlessPhase == 2)
            {
                HUD.ShowTacticalGuide(
                    "結界兵が出現。強攻撃 [△] を2回当てて結界を破れ",
                    "Warded foes! Break the ward with 2 heavy hits [△].",
                    6.0f);
            }
            else if (EndlessPhase % 3 == 0 && lastEndlessBossPhase != EndlessPhase && Enemy.Boss == null)
            {
                lastEndlessBossPhase = EndlessPhase;
                SpawnBossAroundPlayer();
            }
        }

        int targetAlive = Mathf.Min(28, 15 + (EndlessPhase - 1) * 2);
        int alive = Enemy.All.Count;
        if (alive >= targetAlive) return;

        // 大量撃破で残りが目標の1/3以下なら早めに補充。連続出現は最短0.65秒に制限する。
        bool regroup = alive <= targetAlive / 3;
        float readyAt = regroup ? lastEndlessSpawnAt + .65f : nextEndlessSpawnAt;
        if (Time.time < readyAt) return;

        int batch = Mathf.Min(targetAlive - alive, 6);
        int wardedCount = 0;
        if (EndlessPhase >= 2)
        {
            float wardChance = Mathf.Min(.35f, .12f + (EndlessPhase - 2) * .06f);
            for (int i = 0; i < batch; i++)
                if (Random.value < wardChance) wardedCount++;
        }
        SpawnRingAroundPlayer(batch, wardedCount, regroup);

        float interval = Mathf.Max(1.15f, 2.35f - (EndlessPhase - 1) * .16f);
        lastEndlessSpawnAt = Time.time;
        nextEndlessSpawnAt = lastEndlessSpawnAt + interval;
    }

    // プレイヤー周囲360°の安全な足場へバランスよく包囲スポーンさせる
    void SpawnRingAroundPlayer(int count, int wardedCount, bool regroup = false)
    {
        float baseAngle = Random.Range(0f, 360f);
        float step = 360f / Mathf.Max(1, count);
        for (int i = 0; i < count; i++)
        {
            float angleDeg = baseAngle + step * i + Random.Range(-step * .28f, step * .28f);
            Vector3 spawnPos = FindSafeRingPointAroundPlayer(angleDeg, 9.5f, 15.5f);
            if (regroup) spawnPos = FrontRefillPoint(spawnPos);
            int ward = 0;
            if (i < wardedCount)
                ward = (EndlessPhase >= 4 && (endlessSpawnCounter % 3 == 0)) ? 2 : 1;
            endlessSpawnCounter++;
            int mod = endlessSpawnCounter % 5;
            // エンドレスモード限定：高速突進型のウルフを混成投入（通常戦・チュートリアルでは一切出現しない）
            GameObject prefab = enemyPrefab;
            if (ward == 0)
            {
                if (wolfPrefab != null && (mod == 0 || mod == 4)) prefab = wolfPrefab;
                else if (slimePrefab != null && (mod == 1 || mod == 3)) prefab = slimePrefab;
            }
            SpawnAtWorldPosition(prefab, spawnPos, false, ward);
        }
    }

    // 一掃後の正面だけ、次の通常攻撃をコンボ猶予内に届かせやすくする。
    // 先に通常通り抽選した位置を残し、手前の床・壁・見通しが悪ければ元の位置を使う。
    Vector3 FrontRefillPoint(Vector3 original)
    {
        const float leadDistance = 10f;
        Vector3 center = player.position;
        Vector3 offset = Vector3.ProjectOnPlane(original - center, Vector3.up);
        float distance = offset.magnitude;
        if (distance <= leadDistance || Vector3.Dot(player.forward, offset) < distance * Mathf.Cos(75f * Mathf.Deg2Rad))
            return original;

        Vector3 lead = center + offset * (leadDistance / distance);
        if (!TrySampleFloor(lead, out float y)) return original;
        lead.y = y;
        return HasObstacleClearance(lead, .95f) && ArenaGeometry.ClearPath(center, lead) ? lead : original;
    }

    void SpawnBossAroundPlayer()
    {
        float angleDeg = player.eulerAngles.y + Random.Range(-40f, 40f);
        Vector3 spawnPos = FindSafeRingPointAroundPlayer(angleDeg, 11.5f, 15.0f, 1.8f);
        SpawnAtWorldPosition(bossPrefab, spawnPos, true, 0);
        GameManager.Instance?.ShowBanner(UiLanguage.Pick("強敵ボス乱入！", "BOSS INVASION!"), 1.55f);
        CameraFollow.Shake(.22f, .4f);
    }

    Vector3 FindSafeRingPointAroundPlayer(float startAngleDeg, float minRadius, float maxRadius, float clearance = .95f)
    {
        Vector3 center = player.position;
        for (int attempt = 0; attempt < 16; attempt++)
        {
            float angle = (startAngleDeg + attempt * 27f) * Mathf.Deg2Rad;
            float dist = Random.Range(minRadius, maxRadius);
            Vector3 candidate = center + new Vector3(Mathf.Sin(angle) * dist, 0f, Mathf.Cos(angle) * dist);
            if (!TrySampleFloor(candidate, out float floorY)) continue;
            candidate.y = floorY;
            if (!HasObstacleClearance(candidate, clearance)) continue;
            if (!ArenaGeometry.ClearPath(center, candidate)) continue;
            return candidate;
        }

        // 障害物あり・見通しなしでも、最低限クリアランスと安全距離が取れる床を探索
        float fallbackMin = Mathf.Max(5.5f, minRadius * .75f);
        for (int attempt = 0; attempt < 12; attempt++)
        {
            float angle = (startAngleDeg + attempt * 30f) * Mathf.Deg2Rad;
            Vector3 candidate = center + new Vector3(Mathf.Sin(angle) * fallbackMin, 0f, Mathf.Cos(angle) * fallbackMin);
            if (TrySampleFloor(candidate, out float floorY) && HasObstacleClearance(candidate, .65f))
            {
                candidate.y = floorY;
                return candidate;
            }
        }

        Vector3 fb = center + player.forward * fallbackMin;
        if (TrySampleFloor(fb, out float fbY)) fb.y = fbY;
        return fb;
    }

    // 柱や壁の内部・密着位置にスポーンしてスタックするのを防ぐ周囲クリアランス判定
    static bool HasObstacleClearance(Vector3 pos, float radius)
    {
        Vector3 probe = pos + Vector3.up * .85f;
        return ArenaGeometry.ClearDistance(probe, Vector3.forward, radius, .22f) >= radius * .92f
            && ArenaGeometry.ClearDistance(probe, Vector3.back, radius, .22f) >= radius * .92f
            && ArenaGeometry.ClearDistance(probe, Vector3.right, radius, .22f) >= radius * .92f
            && ArenaGeometry.ClearDistance(probe, Vector3.left, radius, .22f) >= radius * .92f;
    }

    static bool TrySampleFloor(Vector3 position, out float y)
    {
        if (ArenaGeometry.SampleMeadowFloor(position, out var meadow))
        {
            y = meadow.point.y;
            return true;
        }
        if (Physics.Raycast(position + Vector3.up * 3.5f, Vector3.down, out var floor, 7.5f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            floor.collider.GetComponentInParent<Enemy>() == null &&
            floor.collider.GetComponentInParent<PlayerController>() == null)
        {
            y = floor.point.y;
            return true;
        }
        y = position.y;
        return false;
    }

    void SpawnWave()
    {
        Wave++;
        GameManager.Instance?.ShowBanner($"WAVE {Wave} / {WaveCount}", 1.1f);
        if (!stormCourt)
        {
            if (Wave == 1)
                HUD.ShowTacticalGuide(
                    "[□] 通常攻撃　[△] 強攻撃を2回当てると属性反応",
                    "[□] Light attack    [△] 2 heavy hits trigger a reaction",
                    6.5f);
            else if (Wave == 2)
                HUD.ShowTacticalGuide(
                    "水色の結界はどの斬撃でも削れる。強攻撃や回避反撃で一気に割ろう！",
                    "Any slash chips the blue ward. Heavy hits or a dodge counter break it faster!",
                    8.0f);
        }
        else if (Wave == 1)
        {
            HUD.ShowTacticalGuide(
                "結界兵には強攻撃 [△] を2回当てて結界を破れ",
                "Break each ward with 2 heavy hits [△].",
                6.5f);
        }
        else if (Wave == 3)
        {
            HUD.ShowTacticalGuide(
                "強化結界兵が出現。属性反応を2回起こせ",
                "Elite ward! Trigger 2 elemental reactions.",
                6.0f);
        }
        int vanguard = 0;
        for (int index = 0; index < EnemiesPerWave; index++)
        {
            var offset = stormCourt ? StormSlot(index) : MeadowSlot(index);
            int ward = WardSegments(index);
            if (UseSoftWard(ward))
                offset = new Vector3(-.9f, 0f, offset.z - .7f);
            var prefab = PickWaveEnemyPrefab(index, ward);
            int lead = Wave > 1 && slimePrefab != null && prefab == slimePrefab && ward == 0 && vanguard < 3
                ? vanguard++ : -1;
            Spawn(prefab, offset, false, ward, lead);
        }
    }

    // A shallow point lets the player cleave the front three before the back rows arrive.
    // Open space around the first ward, mirror the lesson, then spread both wings for W4.
    Vector3 MeadowSlot(int index)
    {
        int row = index / Columns;
        int lane = index % Columns - Columns / 2;
        float anchor = Wave == 2 ? -2.5f : Wave == 3 ? 2.5f : 0f;
        float split = Wave == 1 ? 0f : Wave == 4 ? 1f : .65f;
        float x = anchor + lane * 1.65f + (lane < 0 ? -split : lane > 0 ? split : 0f);
        float depth = 5.85f + row * 1.55f + Mathf.Abs(lane) * (Wave == 4 ? .3f : .65f);
        return new Vector3(x + (row % 2) * .45f, 0f, depth);
    }

    // The conductors stand at x = +/-4.8. Give each wing a visible guard and a
    // follow-up attacker on the inside, then feed the rest along the outer aisle.
    // Alternate the leading side and squeeze the delay as the waves escalate.
    Vector3 StormSlot(int index)
    {
        int side = index % 2 == 0 ? -1 : 1;
        int rank = index / 2;
        int leadingSide = Wave % 2 == 1 ? -1 : 1;
        float lag = side == leadingSide ? 0f : Wave <= 2 ? 2.4f : Wave == 3 ? 1.35f : .65f;
        if (rank == 0) return new Vector3(side * 2.6f, 0f, 6.8f + lag);
        if (rank == 2) return new Vector3(side * 1.65f, 0f, 8.45f + lag);

        int outer = rank == 1 ? 0 : rank - 2;
        int column = outer % 3;
        return new Vector3(side * (7.25f + column * 1.4f), 0f,
            6.9f + column * 1.1f + outer / 3 * 1.55f + lag);
    }

    // 通常ウェーブ：前衛からスライムが軽快に飛び出し、スケルトンと混成編隊を組む
    GameObject PickWaveEnemyPrefab(int index, int wardSegments)
    {
        if (slimePrefab == null || wardSegments > 0) return enemyPrefab;
        if (index < Columns) return (index % 5 != 2) ? slimePrefab : enemyPrefab; // 最前列はスライム中心
        return ((index + Wave) % 3 == 0) ? slimePrefab : enemyPrefab;
    }

    bool UseSoftWard(int wardSegments) =>
        !stormCourt && !IsEndless && !BattleLoadout.IsTutorial && Wave == 2 && wardSegments == 1;

    int WardSegments(int index)
    {
        if (stormCourt)
        {
            if (index == 0 || index == 1) return Wave >= 3 ? 2 : 1;
            return (index == 12 || (Wave >= 3 && index == 13)) ? 1 : 0;
        }
        if (Wave <= 1) return 0;
        if (Wave == 2) return index == 2 ? 1 : 0;
        if (Wave == 3) return (index == 2 || index == 10) ? 1 : 0;
        return (index == 2 || index == 10 || index == 14) ? 1 : 0;
    }

    void SpawnBoss()
    {
        bossReleased = true;
        Spawn(bossPrefab, new Vector3(0f, 0f, stormCourt ? 14f : 10f), true, 0);
        GameManager.Instance?.ShowBanner("FINAL BOSS", 1.65f);
        CameraFollow.Shake(.2f, .4f);
    }

    // Keep the authored formation. When the player has moved far away, let three
    // existing unwarded slimes lead from alternating wings, then a split on Wave 4.
    // Re-seat any slot that would materialise directly on the player or a neighbour.
    Vector3 WaveSlot(Vector3 original, int lead)
    {
        Vector3 to = Vector3.ProjectOnPlane(original - player.position, Vector3.up);
        Vector3 forward = Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized;
        bool behind = Vector3.Dot(to, forward) < 0f;
        bool tooClose = to.sqrMagnitude < (behind ? 5.5f * 5.5f : 4.5f * 4.5f);
        bool distantLead = lead >= 0 && (behind || to.sqrMagnitude > 9f * 9f);
        // The outer Storm aisle intentionally routes around cover. Reserve an
        // unobstructed approach for the combo vanguard, not the entire formation.
        if (!tooClose && !distantLead && FreeSlot(original) &&
            TrySampleFloor(original, out float floorY) && Mathf.Abs(floorY - stageOrigin.y) <= 1.3f)
        {
            original.y = floorY;
            if (HasObstacleClearance(original, .95f) &&
                (lead < 0 || ArenaGeometry.ClearPath(player.position, original)))
                return original;
        }

        float wing = Wave == 2 ? -28f : Wave == 3 ? 28f : 0f;
        if (stormCourt) wing = -wing;
        float bearing = lead >= 0 ? wing + (lead - 1) * (Wave == 4 ? 38f : 16f)
            : Mathf.Clamp(Vector3.SignedAngle(forward, to, Vector3.up), -60f, 60f);
        for (int i = 0; i < 21; i++)
        {
            int slot = i % 7;
            int side = slot % 2 == 0 ? 1 : -1;
            float angle = bearing + side * ((slot + 1) / 2) * 22f;
            if (Mathf.Abs(angle) > 82f) continue;
            float radius = lead >= 0 ? 7.8f + (i / 7) * 1.6f : 5.8f + (i / 7) * 1.65f;
            Vector3 point = player.position + Quaternion.Euler(0f, angle, 0f) * forward * radius;
            if (!FreeSlot(point) || !TrySampleFloor(point, out float y)) continue;
            if (Mathf.Abs(y - player.position.y) > 1.3f) continue;
            point.y = y;
            if (HasObstacleClearance(point, .95f) && ArenaGeometry.ClearPath(player.position, point))
                return point;
        }
        // Facing a wall can invalidate the whole forward fan. Search across the
        // sides/back at a safer distance before resorting to the original slot.
        for (int i = 0; i < 24; i++)
        {
            Vector3 point = player.position + Quaternion.Euler(0f, 90f + i * 15f, 0f) * forward * 7.2f;
            if (!FreeSlot(point) || !TrySampleFloor(point, out float y)) continue;
            if (Mathf.Abs(y - player.position.y) > 1.3f) continue;
            point.y = y;
            if (HasObstacleClearance(point, .95f) && ArenaGeometry.ClearPath(player.position, point))
                return point;
        }
        return original; // retain the existing near-player safety fallback below
    }

    static bool FreeSlot(Vector3 point)
    {
        foreach (var other in Enemy.All)
        {
            Vector3 d = other.transform.position - point;
            if (d.x * d.x + d.z * d.z < 1.3f * 1.3f) return false;
        }
        return true;
    }

    void Spawn(GameObject prefab, Vector3 offset, bool boss, int wardSegments, int lead = -1)
    {
        Vector3 position = stageOrigin + stageRotation * offset;
        if (!boss) position = WaveSlot(position, lead);
        if (TrySampleFloor(position, out float y)) position.y = y;

        // ゴーレム（ボス）や敵がプレイヤーと重なって出現し、物理押し出しで地面をすり抜けるのを防止
        float minPlayerDist = boss ? 7.8f : 2.4f;
        Vector3 flatToPlayer = Vector3.ProjectOnPlane(position - player.position, Vector3.up);
        if (flatToPlayer.sqrMagnitude < minPlayerDist * minPlayerDist)
        {
            float awayAngle = flatToPlayer.sqrMagnitude > .01f
                ? Mathf.Atan2(flatToPlayer.x, flatToPlayer.z) * Mathf.Rad2Deg
                : player.eulerAngles.y;
            position = FindSafeRingPointAroundPlayer(awayAngle, boss ? 9.0f : 3.5f, boss ? 13.5f : 6.5f, boss ? 1.8f : .85f);
        }
        SpawnAtWorldPosition(prefab, position, boss, wardSegments);
    }

    // チュートリアル用の安全な単体/小集団スポーン（プレイヤー前方のクリアランス確保位置）
    public Enemy SpawnTutorialEnemy(Vector3 forwardRightOffset, bool useSlime, float hp = 260f, int wardSegments = 0, float attackCooldownOverride = 2.6f)
    {
        if (player == null) return null;
        if (slimePrefab == null) slimePrefab = Resources.Load<GameObject>("Slime_Prefab");
        if (wolfPrefab == null) wolfPrefab = Resources.Load<GameObject>("Wolf_Prefab");
        Vector3 fwd = Vector3.ProjectOnPlane(player.forward, Vector3.up);
        if (fwd.sqrMagnitude < .01f) fwd = Vector3.forward;
        fwd.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
        Vector3 pos = player.position + fwd * forwardRightOffset.z + right * forwardRightOffset.x;
        if (TrySampleFloor(pos, out float y)) pos.y = y;
        else pos.y = player.position.y;
        if (!HasObstacleClearance(pos, .85f))
            pos = FindSafeRingPointAroundPlayer(player.eulerAngles.y, 4.2f, 7.0f, .85f);

        GameObject prefab = (useSlime && slimePrefab != null) ? slimePrefab : enemyPrefab;
        Vector3 facing = Vector3.ProjectOnPlane(player.position - pos, Vector3.up);
        Quaternion rot = facing.sqrMagnitude > .01f ? Quaternion.LookRotation(facing) : stageRotation;
        GameObject actor = prefab != null ? Instantiate(prefab, pos, rot) : CreateDefault(pos);
        if (!actor.TryGetComponent(out Enemy enemy)) enemy = actor.AddComponent<Enemy>();
        enemy.isBoss = false;
        float height = BodyHeight(actor.transform, 2f);
        float targetHeight = enemy.preferredHeight > .1f ? enemy.preferredHeight : ordinaryHeight;
        actor.transform.localScale *= Mathf.Clamp(targetHeight / height, .35f, 2f);
        enemy.maxHp = hp;
        enemy.attackCooldown = attackCooldownOverride;
        if (wardSegments > 0) enemy.SetWard(wardSegments);
        return enemy;
    }

    void SpawnAtWorldPosition(GameObject prefab, Vector3 position, bool boss, int wardSegments)
    {
        Vector3 facing = Vector3.ProjectOnPlane(player.position - position, Vector3.up);
        Quaternion rotation = facing.sqrMagnitude > .01f ? Quaternion.LookRotation(facing) : stageRotation;
        GameObject actor = prefab != null ? Instantiate(prefab, position, rotation) : CreateDefault(position);
        if (!actor.TryGetComponent(out Enemy enemy)) enemy = actor.AddComponent<Enemy>();
        enemy.isBoss = boss;
        if (boss)
        {
            if (prefab == null)
            {
                actor.transform.localScale *= 2.2f;
                enemy.maxHp = 1200f;
                enemy.attackStyle = Enemy.AttackStyle.GroundSlam;
                enemy.attackRange = 4f;
                enemy.attackDamage = 38f;
                enemy.attackWindup = .8f;
            }
            else
            {
                enemy.attackDamage = Mathf.Max(enemy.attackDamage, 36f);
            }
            if (stormCourt)
            {
                enemy.maxHp = 950f;
                enemy.attackDamage *= 1.18f;
            }
            if (IsEndless)
            {
                enemy.maxHp *= 1f + (EndlessPhase - 1) * .08f;
                enemy.attackDamage *= 1f + (EndlessPhase - 1) * .06f;
            }
            return;
        }

        float height = BodyHeight(actor.transform, 2f);
        float targetHeight = enemy.preferredHeight > .1f ? enemy.preferredHeight : ordinaryHeight;
        actor.transform.localScale *= Mathf.Clamp(targetHeight / height, .35f, 2f);
        if (!stormCourt && !IsEndless && !BattleLoadout.IsTutorial && Wave == 1)
            enemy.openingWave = this;
        float hpScale = IsEndless ? (1f + (EndlessPhase - 1) * .08f) : 1f;
        enemy.maxHp = (stormCourt ? 72f : 48f) * hpScale * Mathf.Max(.2f, enemy.spawnerHpMultiplier);
        enemy.attackDamage = (stormCourt ? 20f : 16f) * (IsEndless ? 1f + (EndlessPhase - 1) * .05f : 1f) * Mathf.Max(.2f, enemy.spawnerDamageMultiplier);
        if (stormCourt) enemy.moveSpeed *= 1.12f;
        if (UseSoftWard(wardSegments)) enemy.SetSoftWard();
        else if (wardSegments > 0) enemy.SetWard(wardSegments);
    }

    static float BodyHeight(Transform actor, float fallback)
    {
        var meshes = actor.GetComponentsInChildren<SkinnedMeshRenderer>();
        if (meshes.Length == 0) return fallback;
        Bounds bounds = meshes[0].bounds;
        foreach (var mesh in meshes) bounds.Encapsulate(mesh.bounds);
        return bounds.size.y > .2f ? bounds.size.y : fallback;
    }

    GameObject CreateDefault(Vector3 pos)
    {
        var root = new GameObject("Enemy");
        root.transform.position = pos;

        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = Vector3.up;
        body.GetComponent<Renderer>().material.color = new Color(0.55f, 0.55f, 0.6f);

        var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(nose.GetComponent<Collider>());
        nose.transform.SetParent(root.transform, false);
        nose.transform.localPosition = new Vector3(0f, 1.5f, 0.45f);
        nose.transform.localScale = Vector3.one * 0.3f;
        nose.GetComponent<Renderer>().material.color = Color.black;

        var col = root.AddComponent<CapsuleCollider>();
        col.center = Vector3.up;
        col.height = 2f;
        col.radius = 0.5f;
        return root;
    }
}
