// Pyrite9 Sleeve Roll — 계산: 걷히는 정점의 손 웨이트를 손목 대리 본으로
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pyrite9.Sleeve
{
    public static partial class SleeveRollShape
    {
        /// <summary>
        /// 걷히는 정점(roll &gt; 0)의 손·손가락 웨이트를 손목 대리 본으로 옮긴다(D6). 대리 본의 바인드 포즈는 손과 같게 —
        /// 대리 본이 손 회전을 따르면(제약 가중치 1) 원래와 똑같이 휘고, 아래팔에 머물면(0) 걷힌 천이 손목을 안 따른다.
        /// 옮긴 정점 수를 돌려준다. 옷이 손 본에 묶여 있지 않거나 옮길 정점이 없으면 0(아무것도 안 바꿈).
        /// keep: 유지하는 PhysBone 소매 체인(10-33) — 손 자손이어도 안 옮긴다. 체인은 통째로 대리 본 밑으로 간다(SleeveRollPb).
        /// slotTo·slotBind(감사 P3, 지금 cloth.bones와 같은 인덱스): slotTo[i]가 있으면 본 i의 걷히는 웨이트는 대리 본 대신 그 본(손가락 그림자)으로,
        /// 그 칸의 바인드 포즈는 slotBind[i]. 칸은 대리 본 뒤에 본 인덱스 순으로 붙는다. 없으면(손가락 웨이트 없는 옷) 전과 같은 결과
        /// </summary>
        internal static int Rebind(SkinnedMeshRenderer cloth, Mesh mesh, Transform hand, Transform proxy, float[] roll, Cache.Entry ce, ICollection<Transform> keep = null,
            Transform[] slotTo = null, Matrix4x4[] slotBind = null)
        {
            var bones = cloth.bones;
            // 손 자리 — 계산용 본으로 찾는다(옷의 손이 MA가 남긴 의상 본·ScaleProxy여도). 대리 본 바인드 포즈도 그 아바타 손 기준(가상 재타깃)이라야
            // 대리 본(아바타 손 회전을 따름)에 옮긴 정점이 원래 자리에 온다
            // 손 본이 메시에 없고 그 자손(소체가 제약으로 따라가게 둔 손 사본 `Hand_L_Const/Hand_L` 등)에만 묶인 옷은 손 바인드 포즈를 유도한다(10-77)
            if (roll == null || !LowerBind(ce.bones, ce.bindposes, hand, null, out var bpHand, ce.boneMap)) return 0;
            var isHand = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++) isHand[i] = bones[i] != null && (bones[i] == hand || bones[i].IsChildOf(hand)) && (keep == null || !keep.Contains(bones[i]));
            int pi = Array.IndexOf(bones, proxy);
            var bp = new List<Matrix4x4>(mesh.bindposes);
            var newBones = new List<Transform>(bones);
            if (pi < 0)
            {
                pi = newBones.Count;
                newBones.Add(proxy);
                bp.Add(bpHand);
            }
            // 본마다 걷히는 웨이트가 갈 칸 — 대리 본, 아니면 손가락 그림자(감사 P3)
            int[] dest = null;
            if (slotTo != null)
                for (int i = 0; i < bones.Length && i < slotTo.Length; i++)
                {
                    if (slotTo[i] == null || !isHand[i]) continue;
                    if (dest == null) { dest = new int[bones.Length]; for (int k = 0; k < dest.Length; k++) dest[k] = pi; }
                    int to = newBones.IndexOf(slotTo[i]);
                    if (to < 0)
                    {
                        to = newBones.Count;
                        newBones.Add(slotTo[i]);
                        bp.Add(slotBind[i]);
                    }
                    dest[i] = to;
                }

            var per = mesh.GetBonesPerVertex();
            var bw = mesh.GetAllBoneWeights();
            var outPer = new byte[per.Length];
            var outW = new List<BoneWeight1>(bw.Length);
            var tmp = new List<BoneWeight1>(8);
            var toShadow = new List<BoneWeight1>(4);
            int c = 0, moved = 0;
            for (int v = 0; v < per.Length; v++)
            {
                tmp.Clear();
                toShadow.Clear();
                float toProxy = 0f;
                for (int j = 0; j < per[v]; j++, c++)
                {
                    var b = bw[c];
                    if (roll[v] > 0f && b.boneIndex < isHand.Length && isHand[b.boneIndex])
                    {
                        int to = dest != null ? dest[b.boneIndex] : pi;
                        if (to == pi) { toProxy += b.weight; continue; }
                        int at = toShadow.FindIndex(x => x.boneIndex == to);
                        if (at < 0) toShadow.Add(new BoneWeight1 { boneIndex = to, weight = b.weight });
                        else toShadow[at] = new BoneWeight1 { boneIndex = to, weight = toShadow[at].weight + b.weight };
                    }
                    else tmp.Add(b);
                }
                if (toProxy > 0f || toShadow.Count > 0)
                {
                    if (toProxy > 0f) tmp.Add(new BoneWeight1 { boneIndex = pi, weight = toProxy });
                    tmp.AddRange(toShadow);
                    tmp.Sort((x, y) => y.weight.CompareTo(x.weight)); // Unity: 정점마다 무거운 순 — 안 옮긴 정점은 이미 그 순서
                    moved++;
                }
                outPer[v] = (byte)tmp.Count;
                outW.AddRange(tmp);
            }
            if (moved == 0) return 0; // 걷히는 천에 손 웨이트가 없다(Lapwing 볼레로) — 본·웨이트는 그대로
            using (var nPer = new Unity.Collections.NativeArray<byte>(outPer, Unity.Collections.Allocator.Temp))
            using (var nW = new Unity.Collections.NativeArray<BoneWeight1>(outW.ToArray(), Unity.Collections.Allocator.Temp))
                mesh.SetBoneWeights(nPer, nW);
            mesh.bindposes = bp.ToArray();
            cloth.bones = newBones.ToArray();
            return moved;
        }

        /// <summary>
        /// 걷히는 정점(roll &gt; 0)의 slotTo[i] 본 웨이트만 그 칸(따라가기 그림자, 0.1.3-beta4)으로. 칸은 본 목록 끝에 본 인덱스 순으로 붙고, 바인드 포즈는 본 i의 실제 바인드 포즈.
        /// 안 걷히는 정점은 그대로(위팔 쪽 소매는 전처럼 흔들림). 옮긴 정점 수를 돌려준다 — 0이면 아무것도 안 바꿈. Rebind와 따로(대상 없는 아바타는 출력이 그대로)
        /// </summary>
        internal static int MoveToFollow(SkinnedMeshRenderer cloth, Mesh mesh, float[] roll, Transform[] slotTo)
        {
            if (roll == null || slotTo == null) return 0;
            var bones = cloth.bones;
            var oldBp = mesh.bindposes;
            var newBones = new List<Transform>(bones);
            var bp = new List<Matrix4x4>(oldBp);
            var dest = new int[bones.Length];
            bool any = false;
            for (int i = 0; i < dest.Length; i++)
            {
                dest[i] = -1;
                any |= i < slotTo.Length && slotTo[i] != null && i < oldBp.Length;
            }
            if (!any) return 0;
            // 본 목록과 바인드 포즈 길이가 다른 렌더러 — 새 칸이 같은 인덱스를 가리키게 짧은 쪽을 채운다
            while (bp.Count < newBones.Count) bp.Add(Matrix4x4.identity);
            while (newBones.Count < bp.Count) newBones.Add(null);
            for (int i = 0; i < dest.Length && i < slotTo.Length; i++)
            {
                if (slotTo[i] == null || i >= oldBp.Length) continue;
                dest[i] = newBones.Count;
                newBones.Add(slotTo[i]);
                bp.Add(oldBp[i]);
            }

            var per = mesh.GetBonesPerVertex().ToArray();
            var bw = mesh.GetAllBoneWeights();
            var outW = new List<BoneWeight1>(bw.Length);
            var tmp = new List<BoneWeight1>(8);
            int c = 0, moved = 0;
            for (int v = 0; v < per.Length; v++)
            {
                tmp.Clear();
                bool hit = false;
                for (int j = 0; j < per[v]; j++, c++)
                {
                    var b = bw[c];
                    if (v < roll.Length && roll[v] > 0f && b.weight > 0f && b.boneIndex < dest.Length && dest[b.boneIndex] >= 0)
                    {
                        tmp.Add(new BoneWeight1 { boneIndex = dest[b.boneIndex], weight = b.weight });
                        hit = true;
                    }
                    else tmp.Add(b);
                }
                if (hit)
                {
                    var sorted = System.Linq.Enumerable.ToList(System.Linq.Enumerable.OrderByDescending(tmp, x => x.weight));   // 무거운 순(같은 값은 원래 순서)
                    tmp.Clear(); tmp.AddRange(sorted);
                    moved++;
                }
                outW.AddRange(tmp);
            }
            if (moved == 0) return 0;
            using (var nPer = new Unity.Collections.NativeArray<byte>(per, Unity.Collections.Allocator.Temp))
            using (var nW = new Unity.Collections.NativeArray<BoneWeight1>(outW.ToArray(), Unity.Collections.Allocator.Temp))
                mesh.SetBoneWeights(nPer, nW);
            mesh.bindposes = bp.ToArray();
            cloth.bones = newBones.ToArray();
            return moved;
        }

        /// <summary>걷히는 정점(roll &gt; 0)에 웨이트가 있는 본 — PhysBone 소매 찾기</summary>
        internal static HashSet<Transform> BonesOnRolled(Cache cache, SkinnedMeshRenderer cloth, float[] roll)
        {
            var ce = cache.Get(cloth);
            var set = new HashSet<Transform>();
            var per = ce.mesh.GetBonesPerVertex();
            var bw = ce.mesh.GetAllBoneWeights();
            var bones = ce.rawBones;   // 실제 Transform — PhysBone 체인 본과 비교한다
            int c = 0;
            for (int v = 0; v < per.Length; v++)
                for (int j = 0; j < per[v]; j++, c++)
                    if (v < roll.Length && roll[v] > 0f && bw[c].weight >= 0.01f && bw[c].boneIndex < bones.Length && bones[bw[c].boneIndex] != null)
                        set.Add(bones[bw[c].boneIndex]);
            return set;
        }

        /// <summary>메시에 웨이트가 실린 본</summary>
        internal static HashSet<Transform> WeightedBones(SkinnedMeshRenderer g)
        {
            var set = new HashSet<Transform>();
            var bones = g.bones;
            foreach (var w in g.sharedMesh.GetAllBoneWeights())
                if (w.weight > 0f && w.boneIndex < bones.Length && bones[w.boneIndex] != null) set.Add(bones[w.boneIndex]);
            return set;
        }

        /// <summary>이 본들이 주로 잡는 정점이 팔뚝 tMin보다 손목 쪽까지 가나 — 위팔 밑 소매. t = 그 정점 중 가장 손목 쪽</summary>
        internal static bool Reaches(Cache cache, SkinnedMeshRenderer cloth, Animator animator, bool left, ICollection<Transform> pick, float tMin, out float t)
        {
            t = float.MinValue;
            var ce = cache.Get(cloth);
            if (GetForearm(animator, left, ce.bones, ce.bindposes, out var f, ce.boneMap) != null) return false;
            var w = Weights(ce.rawBones, ce.mesh, new HashSet<Transform>(pick).Contains);   // pick은 실제 체인 본
            var verts = ce.Vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                if (w[i] < 0.5f) continue;
                f.Cyl(verts[i], out var vt, out _, out _);
                if (vt > t) t = vt;
            }
            return t >= tMin;
        }

        /// <summary>손 본의 바인드 포즈 회전을 아래팔 기준으로 — 대리 본의 쉬는 자세(제약 가중치 0일 때)</summary>
        internal static bool BindLocalRotation(Cache.Entry ce, Transform lower, Transform hand, out Quaternion rot)
        {
            rot = Quaternion.identity;
            // 아래팔·손 본이 메시에 없고 자손(트위스트, 소체의 제약 사본 등)에만 묶인 옷도 바인드 포즈를 유도해 쓴다(10-75·77)
            if (!LowerBind(ce.bones, ce.bindposes, hand, null, out var bpHand, ce.boneMap)) return false;
            if (!LowerBind(ce.bones, ce.bindposes, lower, hand, out var bpLower, ce.boneMap)) return false;
            rot = (bpLower * bpHand.inverse).rotation;
            return true;
        }

        /// <summary>손 본의 바인드 포즈 스케일을 아래팔 기준으로 — 대리 본의 걷은 상태 스케일(감사 P2). 아바타 본에 바로 묶인 옷은 보통 1,
        /// MA가 합치며 손 본 스케일을 바인드 포즈에 상쇄해 넣은 옷은 그 손 스케일. BindLocalRotation과 같은 바인드 포즈를 읽기만 한다</summary>
        internal static bool BindLocalScale(Cache.Entry ce, Transform lower, Transform hand, out Vector3 scale)
        {
            scale = Vector3.one;
            if (!LowerBind(ce.bones, ce.bindposes, hand, null, out var bpHand, ce.boneMap)) return false;
            if (!LowerBind(ce.bones, ce.bindposes, lower, hand, out var bpLower, ce.boneMap)) return false;
            scale = (bpLower * bpHand.inverse).lossyScale;
            return true;
        }

        /// <summary>MatchSkin 결과 — 바꾼 정점 수, 본 수 제한으로 나눈 칸을 반올림한 정점 수(그중 그래도 넘어 그대로 둔 수 kept), 피부 표본이 없어 건너뛴 정점 수, "본 → 따라갈 본"별 정점 수</summary>
        internal sealed class ShareResult
        {
            public int vertices, rounded, kept, skipped;
            public readonly SortedDictionary<string, int> moves = new SortedDictionary<string, int>(StringComparer.Ordinal);
        }

        // 피부 몫 표본 칸 — t 0.05(−0.2 ~ 1.4) × 둘레 8
        const float ShareT0 = -0.2f, ShareDT = 0.05f;
        const int ShareNT = 32, ShareNA = 8;
        /// <summary>이보다 작은 몫 차이는 그대로 둔다(팔뚝 길이 비율이 아니라 웨이트)</summary>
        const float ShareMin = 0.01f;

        /// <summary>
        /// 걷힌 소맷단이 걷힌 자리의 피부와 같이 움직이게(0.1.4-beta1, 문의 10-115 → docs 10-116).
        /// 걷힌 정점(roll &gt; 0)은 원래 자리(손목 쪽)의 웨이트를 그대로 갖고 팔꿈치 쪽으로 올라간다. 아래팔과 따로 도는 본(트위스트 등 Constraint·애니메이션이
        /// 움직이는 본, 그 밑)의 몫이 걷힌 자리의 피부 몫과 다르면 손목을 굽히거나 돌릴 때 고리가 피부에서 처지거나 솟는다.
        /// 아래팔 서브트리(손 밑 빼고)의 본을 "따로 도는 본" 단위(클래스 = 그 본부터 아래팔까지 가장 가까운 움직이는 본, 없으면 아래팔)로 묶어
        /// 몸 피부(bodies)가 걷힌 자리(t·둘레)에서 클래스마다 갖는 몫 s를 재고, 정점의 그 영역 웨이트 합 W에 대해 목표 c = W·s를 맞춘다.
        /// 남는 클래스의 본 X에서 모자란 클래스(뿌리 D)로 옮기는 몫은 그림자(shadowFor: 내림 = X와 같이, 걷음 = D에 고정)로 — 내림 모양은 그대로다.
        /// 만든 칸(대리 본·손가락·따라가기·체인 그림자 — 걷음에서 아래팔에 고정)은 아래팔 클래스로 센다. 걷힌 손목 쪽 정점의 웨이트는 대부분 대리 본에 있어서
        /// 그것을 못 옮기면 트위스트 몫이 모자란 정점을 고칠 수 없다 — 그림자 소스를 대리 본으로 두면 내림은 대리 본 그대로다. 움직이는 본(skip — MovingBones·유지 체인)은 셈에서 뺀다.
        /// 몸 사본(Cache.BodyOf)은 그 휴머노이드 본으로 본다. 옮길 몫은 통째로 들어가는 칸부터 통째로(본 수 그대로), 나머지만 칸 하나를 나눈다.
        /// 그래도 본 수가 max(4, 원래 수)를 넘는 정점은 나눈 칸을 0/1로 반올림(절반 이상이면 통째로), 그래도 넘으면 그 정점은 그대로.
        /// 바꿀 게 없으면 null — 메시·본 목록 그대로.
        /// 피부 표본 자리는 되돌리기가 푸는 셰이프를 뺀 입은 모양(UnhiddenVertices, coverEnd = 이쪽 소매가 덮던 구간의 끝 — 되돌리기와 같은 값) — 걷으면 그 숨김이 풀리고,
        /// 숨김 셰이프가 팔뚝 정점을 몇 줄로 모아 둔 몸(Lapwing Body2)에서 입은 모양으로 뜨면 표본이 그 줄에만 몰린다(docs 10-117)
        /// </summary>
        internal static ShareResult MatchSkin(SkinnedMeshRenderer cloth, Mesh mesh, Cache cache, Animator animator, bool left, float[] roll, float coverEnd,
            IList<SkinnedMeshRenderer> bodies, Func<Transform, bool> driven, Func<Transform, bool> skip, Func<Transform, Transform, Matrix4x4, Transform> shadowFor)
        {
            var ce = cache.Get(cloth);
            if (roll == null || bodies == null || GetForearm(animator, left, ce.bones, ce.bindposes, out var f, ce.boneMap) != null) return null;
            if (!LowerBind(ce.bones, ce.bindposes, f.lower, f.hand, out var bpLower, ce.boneMap)) return null;
            int si = mesh.GetBlendShapeIndex(SrSide.ShapeName(left));
            if (si < 0) return null;
            var body = cache.BodyOf(animator);
            Transform lower = f.lower, hand = f.hand;
            var memo = new Dictionary<Transform, Transform>();
            // 클래스 뿌리 — 아래팔(또는 그 몸 사본)까지 올라가며 가장 가까운 움직이는 본, 없으면 아래팔. 손 밑이거나 아래팔 밖이면 null
            Transform ClassOf(Transform x)
            {
                if (memo.TryGetValue(x, out var got)) return got;
                Transform first = null, res = null;
                for (var p = x; p != null; p = p.parent)
                {
                    body.TryGetValue(p, out var h);
                    if (p == lower || h == lower) { res = first != null ? first : lower; break; }
                    if (p == hand) break;   // 손 밑은 대리 본·유지 체인 몫. 손 사본이 다른 데 있으면 그냥 움직이는 본이다
                    if (first == null && driven(p)) first = p;
                }
                memo[x] = res;
                return res;
            }

            // 몸 피부 — 걷힌 자리 칸마다 클래스 몫 합(정점마다 그 영역 안에서 1로 맞춘 몫)과 정점 수
            var acc = new Dictionary<Transform, float>[ShareNT, ShareNA];
            var cnt = new int[ShareNT, ShareNA];
            var share = new Dictionary<Transform, float>();
            bool anyClass = false;
            foreach (var b in bodies)
            {
                if (b == null || b == cloth || b.sharedMesh == null) continue;
                var se = cache.Get(b);
                if (!LowerBind(se.bones, se.bindposes, lower, hand, out var bpS, se.boneMap)) continue;
                var toCloth = f.laToMesh * bpS;
                var bb = b.bones;
                var sv = UnhiddenVertices(b, animator, left, coverEnd, cache);
                var per = se.mesh.GetBonesPerVertex();
                var bw = se.mesh.GetAllBoneWeights();
                int c = 0;
                for (int v = 0; v < per.Length; v++)
                {
                    share.Clear();
                    float tot = 0f;
                    for (int k = 0; k < per[v]; k++, c++)
                    {
                        var w = bw[c];
                        if (w.weight <= 0f || w.boneIndex >= bb.Length || bb[w.boneIndex] == null) continue;
                        var K = ClassOf(bb[w.boneIndex]);
                        if (K == null) continue;
                        share.TryGetValue(K, out var s0);
                        share[K] = s0 + w.weight;
                        tot += w.weight;
                    }
                    if (tot <= 0.3f || v >= sv.Length || float.IsNaN(sv[v].x)) continue;
                    f.Cyl(toCloth.MultiplyPoint3x4(sv[v]), out var t, out _, out var a);
                    int ti = Mathf.FloorToInt((t - ShareT0) / ShareDT);
                    if (ti < 0 || ti >= ShareNT) continue;
                    int ai = ShareA(a);
                    var d = acc[ti, ai] ?? (acc[ti, ai] = new Dictionary<Transform, float>());
                    foreach (var kv in share)
                    {
                        d.TryGetValue(kv.Key, out var s1);
                        d[kv.Key] = s1 + kv.Value / tot;
                        if (kv.Key != lower) anyClass = true;
                    }
                    cnt[ti, ai]++;
                }
            }

            var bones = cloth.bones;
            var bp = mesh.bindposes;
            // 칸 종류: −1 셈 밖(그대로), 0 만든 칸(못 옮기는 아래팔 몫), 1 옮길 수 있는 본(slotClass)
            var raw = new HashSet<Transform>();
            foreach (var r in ce.rawBones) if (r != null) raw.Add(r);
            var kind = new int[bones.Length];
            var slotClass = new Transform[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                kind[i] = -1;
                if (b == null || i >= bp.Length) continue;
                // 만든 칸(대리 본·손가락·따라가기·체인 그림자) — 걷음에서 아래팔에 고정되니 아래팔 몫. 그림자의 소스로 써도 내림은 그대로라 옮길 수 있다
                if (!raw.Contains(b)) { if (b.IsChildOf(lower)) { kind[i] = 1; slotClass[i] = lower; } continue; }
                if (skip(b)) continue;
                var K = ClassOf(b);
                if (K == null) continue;
                kind[i] = 1;
                slotClass[i] = K;
                if (K != lower) anyClass = true;
            }
            // 피부도 옷도 아래팔 하나뿐이면 맞출 게 없다
            if (!anyClass) return null;

            Dictionary<Transform, float> Lookup(float t, float a)
            {
                int ti = Mathf.FloorToInt((t - ShareT0) / ShareDT);
                int ai = ShareA(a);
                if (ti >= 0 && ti < ShareNT && cnt[ti, ai] > 0) return Scaled(acc[ti, ai], 1f / cnt[ti, ai]);
                ti = Mathf.Clamp(ti, 0, ShareNT - 1);   // 칸 범위(t −0.2 ~ 1.4) 밖은 끝 줄에서 찾는다(docs 10-117) — 전엔 바로 건너뜀
                for (int dt = 0; dt <= 3; dt++)   // 같은 t 줄 평균 → 가장 가까운 줄(±3칸)
                    foreach (int tj in dt == 0 ? new[] { ti } : new[] { ti - dt, ti + dt })
                    {
                        if (tj < 0 || tj >= ShareNT) continue;
                        int n = 0;
                        var sum = new Dictionary<Transform, float>();
                        for (int aj = 0; aj < ShareNA; aj++)
                        {
                            if (cnt[tj, aj] == 0) continue;
                            n += cnt[tj, aj];
                            foreach (var kv in acc[tj, aj]) { sum.TryGetValue(kv.Key, out var s); sum[kv.Key] = s + kv.Value; }
                        }
                        if (n > 0) return Scaled(sum, 1f / n);
                    }
                return null;
            }

            var dV = new Vector3[mesh.vertexCount];
            mesh.GetBlendShapeFrameVertices(si, mesh.GetBlendShapeFrameCount(si) - 1, dV, null, null);
            var verts = ce.Vertices;
            var perV = mesh.GetBonesPerVertex().ToArray();
            var all = mesh.GetAllBoneWeights().ToArray();
            var newBones = new List<Transform>(bones);
            var newBp = new List<Matrix4x4>(bp);
            while (newBp.Count < newBones.Count) newBp.Add(Matrix4x4.identity);
            while (newBones.Count < newBp.Count) newBones.Add(null);
            var slotOf = new Dictionary<(int, Transform), int>();
            var res = new ShareResult();
            var outW = new List<BoneWeight1>(all.Length);
            var entries = new List<BoneWeight1>(8);
            var o = new Dictionary<Transform, float>();
            var surplus = new Dictionary<Transform, float>();
            var deficit = new Dictionary<Transform, float>();
            var moveTo = new Dictionary<(int, Transform), float>();
            var avail = new List<(int slot, float w)>();
            var remK = new Dictionary<Transform, float>();
            int at = 0;
            for (int v = 0; v < perV.Length; v++)
            {
                entries.Clear();
                for (int k = 0; k < perV[v]; k++) entries.Add(all[at + k]);
                at += perV[v];
                if (v >= roll.Length || roll[v] <= 0f || v >= verts.Length || v >= dV.Length) { outW.AddRange(entries); continue; }
                o.Clear();
                float W = 0f;
                foreach (var e in entries)
                {
                    if (e.weight <= 0f || e.boneIndex >= kind.Length || kind[e.boneIndex] < 0) continue;
                    W += e.weight;
                    var K = slotClass[e.boneIndex];
                    o.TryGetValue(K, out var s);
                    o[K] = s + e.weight;
                }
                if (W < ShareMin || o.Count == 0) { outW.AddRange(entries); continue; }
                f.Cyl(verts[v] + dV[v], out var t, out _, out var a);
                var sk = Lookup(t, a);
                if (sk == null) { res.skipped++; outW.AddRange(entries); continue; }
                // 남는 클래스 / 모자란 클래스
                surplus.Clear(); deficit.Clear();
                float sumE = 0f, sumD = 0f;
                foreach (var kv in o)
                {
                    sk.TryGetValue(kv.Key, out var sh);
                    float e = kv.Value - W * sh;
                    if (e > ShareMin) { surplus[kv.Key] = e; sumE += e; }
                }
                foreach (var kv in sk)
                {
                    o.TryGetValue(kv.Key, out var ok);
                    float d = W * kv.Value - ok;
                    if (d > ShareMin) { deficit[kv.Key] = d; sumD += d; }
                }
                if (surplus.Count == 0 || deficit.Count == 0) { outW.AddRange(entries); continue; }
                float total = Mathf.Min(sumE, sumD);
                // 옮길 몫 — 모자란 클래스마다(많이 모자란 순) 남는 클래스의 칸에서. 통째로 들어가는 칸은 통째로(칸 하나가 그림자 하나로 — 본 수 그대로),
                // 남은 만큼만 칸 하나를 나눈다(본 +1). LBS는 웨이트에 선형이라 어느 칸에서 옮기든 걷음 모양은 같다 — 칸 고르기는 본 수만 바꾼다
                moveTo.Clear();
                avail.Clear();
                foreach (var e in entries)
                    if (e.weight > ShareMin && e.boneIndex < kind.Length && kind[e.boneIndex] == 1 && surplus.ContainsKey(slotClass[e.boneIndex])) avail.Add((e.boneIndex, e.weight));
                avail.Sort((x, y) => y.w != x.w ? y.w.CompareTo(x.w) : x.slot.CompareTo(y.slot));
                var used = new float[avail.Count];
                remK.Clear();
                foreach (var kv in surplus) remK[kv.Key] = kv.Value * total / sumE;
                var split = new List<(int q, Transform D, float amt)>();
                var needs = new List<KeyValuePair<Transform, float>>(deficit);
                needs.Sort((x, y) => y.Value != x.Value ? y.Value.CompareTo(x.Value) : string.CompareOrdinal(x.Key.name, y.Key.name));
                foreach (var dk in needs)
                {
                    float need = dk.Value * total / sumD;
                    for (int q = 0; q < avail.Count && need > ShareMin; q++)
                    {
                        var K = slotClass[avail[q].slot];
                        float free = avail[q].w;
                        if (used[q] > 0f || free > need + ShareMin || free > remK[K] + ShareMin) continue;
                        Accum(moveTo, (avail[q].slot, dk.Key), free);
                        used[q] = free; need -= free; remK[K] -= free;
                    }
                    for (int q = 0; q < avail.Count && need > ShareMin; q++)
                    {
                        var K = slotClass[avail[q].slot];
                        float amt = Mathf.Min(need, Mathf.Min(remK[K], avail[q].w - used[q]));
                        if (amt <= ShareMin) continue;
                        Accum(moveTo, (avail[q].slot, dk.Key), amt);
                        split.Add((q, dk.Key, amt));
                        used[q] += amt; need -= amt; remK[K] -= amt;
                        break;
                    }
                }
                if (moveTo.Count == 0) { outW.AddRange(entries); continue; }
                // 본 수 제한 max(4, 원래 수) — 넘으면 나눈 칸을 반올림(나눈 몫이 그 칸의 절반 이상이면 통째로, 아니면 안 옮김). 그래도 넘으면 그 정점은 그대로
                if (Count(entries, moveTo) > Math.Max(4, Count(entries, null)))
                {
                    res.rounded++;
                    foreach (var (q, D, amt) in split)
                    {
                        int s = avail[q].slot;
                        if (amt >= avail[q].w * 0.5f) moveTo[(s, D)] = avail[q].w - (used[q] - amt) + (moveTo[(s, D)] - amt);
                        else { moveTo[(s, D)] -= amt; if (moveTo[(s, D)] <= 1e-6f) moveTo.Remove((s, D)); }
                    }
                    if (moveTo.Count == 0 || Count(entries, moveTo) > Math.Max(4, Count(entries, null))) { res.kept++; outW.AddRange(entries); continue; }
                }
                // 적용 — 원래 칸에서 빼고, (본, 따라갈 클래스) 그림자 칸에 더한다. 무거운 순
                var w2 = new Dictionary<int, float>();
                var order = new List<int>();
                foreach (var e in entries) { if (!w2.ContainsKey(e.boneIndex)) order.Add(e.boneIndex); Accum(w2, e.boneIndex, e.weight); }
                foreach (var kv in moveTo)
                {
                    int i = kv.Key.Item1;
                    var D = kv.Key.Item2;
                    if (!slotOf.TryGetValue((i, D), out var to))
                    {
                        var bpD = D == lower ? bpLower : BindOf(bones, bp, D, lower, bpLower);
                        var sh = shadowFor(bones[i], D, bpD * bp[i].inverse);
                        if (sh == null) continue;
                        to = newBones.Count;
                        newBones.Add(sh);
                        newBp.Add(bp[i]);
                        slotOf[(i, D)] = to;
                    }
                    Accum(w2, i, -kv.Value);
                    if (!w2.ContainsKey(to)) order.Add(to);
                    Accum(w2, to, kv.Value);
                    var key = $"{bones[i].name} → {D.name}";
                    res.moves.TryGetValue(key, out var n0);
                    res.moves[key] = n0 + 1;
                }
                var list = new List<BoneWeight1>();
                foreach (int i in order) if (w2[i] > 1e-6f) list.Add(new BoneWeight1 { boneIndex = i, weight = w2[i] });
                var sorted = System.Linq.Enumerable.ToList(System.Linq.Enumerable.OrderByDescending(list, x => x.weight));
                perV[v] = (byte)sorted.Count;
                outW.AddRange(sorted);
                res.vertices++;
            }
            if (res.vertices == 0) return res.skipped > 0 ? res : null;
            using (var nPer = new Unity.Collections.NativeArray<byte>(perV, Unity.Collections.Allocator.Temp))
            using (var nW = new Unity.Collections.NativeArray<BoneWeight1>(outW.ToArray(), Unity.Collections.Allocator.Temp))
                mesh.SetBoneWeights(nPer, nW);
            mesh.bindposes = newBp.ToArray();
            cloth.bones = newBones.ToArray();
            return res;
        }

        static int ShareA(float a) => ((int)((a + Mathf.PI) / (2f * Mathf.PI) * ShareNA) % ShareNA + ShareNA) % ShareNA;

        // 정점의 본 수 — moves(칸, 따라갈 클래스 → 옮길 몫)를 적용한 뒤. null = 지금
        static int Count(List<BoneWeight1> entries, Dictionary<(int, Transform), float> moves)
        {
            var w = new Dictionary<int, float>();
            foreach (var e in entries) if (e.weight > 0f) Accum(w, e.boneIndex, e.weight);
            int n = 0;
            if (moves != null)
                foreach (var kv in moves) { Accum(w, kv.Key.Item1, -kv.Value); if (kv.Value > 1e-6f) n++; }
            foreach (var kv in w) if (kv.Value > 1e-5f) n++;
            return n;
        }

        static Dictionary<Transform, float> Scaled(Dictionary<Transform, float> d, float k)
        {
            var r = new Dictionary<Transform, float>(d.Count);
            foreach (var kv in d) r[kv.Key] = kv.Value * k;
            return r;
        }

        static void Accum<TK>(Dictionary<TK, float> d, TK key, float v)
        {
            d.TryGetValue(key, out var s);
            d[key] = s + v;
        }

        // 본 D의 바인드 포즈(메시 공간) — 메시에 있으면 그것, 없으면 아래팔 바인드 포즈에서 지금 자세로 유도(LowerBind와 같은 가정: 지금 자세 = 바인드 자세)
        static Matrix4x4 BindOf(Transform[] bones, Matrix4x4[] bp, Transform D, Transform lower, Matrix4x4 bpLower)
        {
            int i = Array.IndexOf(bones, D);
            if (i >= 0 && i < bp.Length) return bp[i];
            return D.worldToLocalMatrix * lower.localToWorldMatrix * bpLower;
        }
    }
}
