using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SwitchD.Core;
using SwitchD.Player;
using SwitchD.World;
using UnityEngine;

namespace SwitchD.Tests
{
    /// <summary>
    /// T20 자동 테스트 (TechDesign 12장). Window > General > Test Runner > EditMode 에서 실행.
    /// </summary>
    public abstract class TestWithObjects
    {
        readonly List<GameObject> created = new List<GameObject>();

        protected GameObject Make(string name)
        {
            var go = new GameObject(name);
            created.Add(go);
            return go;
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var go in created)
                if (go != null) Object.DestroyImmediate(go);
            created.Clear();
        }

        protected ProjectionProxy MakeProxy(float minDepth, float maxDepth)
        {
            var go = Make("Proxy");
            go.AddComponent<BoxCollider>();
            var proxy = go.AddComponent<ProjectionProxy>();
            proxy.Init(null, minDepth, maxDepth);
            return proxy;
        }

        protected DimensionObject MakeBlock(string name, Vector3 center, Vector3 size, int layer = 0)
        {
            var go = Make(name);
            go.layer = layer;
            go.transform.position = center;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            var dim = go.AddComponent<DimensionObject>();
            dim.collider3D = box;
            return dim;
        }
    }

    // ----------------------------------------------------------------------
    // T17 깊이 스냅 규칙
    // ----------------------------------------------------------------------
    public class DepthSnapRulesTests : TestWithObjects
    {
        const float Radius = 0.35f;

        [Test]
        public void 현재_깊이가_발판_범위_안이면_유지한다()
        {
            var supports = new[] { MakeProxy(-1f, 1f), MakeProxy(4f, 6f) };
            bool moved = DepthSnapRules.TryChooseDepth(0.5f, supports, Radius, out _, out _);
            Assert.IsFalse(moved);
        }

        [Test]
        public void 범위_밖이면_카메라에_가장_가까운_발판을_고른다()
        {
            var supports = new[] { MakeProxy(4f, 6f), MakeProxy(-6f, -4f) };
            bool moved = DepthSnapRules.TryChooseDepth(0f, supports, Radius, out float target, out int index);

            Assert.IsTrue(moved);
            Assert.AreEqual(1, index, "MinDepth가 더 작은(앞쪽) 발판");
            Assert.AreEqual(-4f - Radius, target, 1e-4f, "현재 깊이에서 가장 가까운, 가장자리에서 반경만큼 안쪽");
        }

        [Test]
        public void 좁은_발판은_가운데로_선다()
        {
            Assert.AreEqual(2.25f, DepthSnapRules.ClampInto(0f, 2f, 2.5f, Radius), 1e-4f);
        }

        [Test]
        public void 발판이_없으면_이동하지_않는다()
        {
            bool moved = DepthSnapRules.TryChooseDepth(0f, new ProjectionProxy[0], Radius, out _, out int index);
            Assert.IsFalse(moved);
            Assert.AreEqual(-1, index);
        }
    }

    // ----------------------------------------------------------------------
    // T18 2D→3D 빈 공간 탐색 순서
    // ----------------------------------------------------------------------
    public class DepthSearchTests
    {
        [Test]
        public void 가까운_순서로_번갈아_탐색한다()
        {
            var list = DepthSearch.Candidates(0f, -2f, 2f, 0.5f).ToList();
            CollectionAssert.AreEqual(new[] { 0.5f, -0.5f, 1f, -1f, 1.5f, -1.5f, 2f, -2f }, list);
        }

        [Test]
        public void 스테이지_깊이_범위를_벗어나지_않는다()
        {
            var list = DepthSearch.Candidates(1.8f, -2f, 2f, 0.5f).ToList();
            Assert.IsTrue(list.All(d => d >= -2f && d <= 2f));
            Assert.AreEqual(1.3f, list[0], 1e-4f, "+0.5는 범위 밖이므로 -0.5가 먼저");
        }
    }

    // ----------------------------------------------------------------------
    // T13 투영 프록시 생성
    // ----------------------------------------------------------------------
    public class ProjectionBuilderTests : TestWithObjects
    {
        [Test]
        public void 프록시는_원본과_같은_화면_크기로_스테이지_깊이_전체를_덮는다()
        {
            if (GameLayers.World2D < 0) Assert.Ignore("World2D 레이어가 없습니다 (프로젝트 초기 설정 필요)");

            var a = MakeBlock("A", new Vector3(0f, 0.5f, -4f), new Vector3(2f, 1f, 2f)); // 깊이 -5 ~ -3
            var b = MakeBlock("B", new Vector3(3f, 1f, 6f), new Vector3(2f, 2f, 2f));    // 깊이  5 ~  7

            var builder = Make("Builder").AddComponent<ProjectionColliderBuilder>();
            builder.depthMargin = 10f;
            builder.Rebuild(new[] { a, b });

            Assert.AreEqual(2, builder.Proxies.Count);
            Assert.AreEqual(-5f, builder.StageMinDepth, 1e-4f);
            Assert.AreEqual(7f, builder.StageMaxDepth, 1e-4f);

            var proxyA = builder.Proxies.First(p => p.Source == a);
            Assert.AreEqual(GameLayers.World2D, proxyA.gameObject.layer);
            Assert.AreEqual(2f, proxyA.Box.size.x, 1e-4f, "가로는 원본과 같음");
            Assert.AreEqual(1f, proxyA.Box.size.y, 1e-4f, "세로는 원본과 같음");
            Assert.AreEqual(12f + 20f, proxyA.Box.size.z, 1e-4f, "깊이 = 스테이지 깊이 + 여유×2");
            Assert.AreEqual(1f, proxyA.transform.position.z, 1e-4f, "스테이지 깊이 중앙");
            Assert.AreEqual(-5f, proxyA.MinDepth, 1e-4f);
            Assert.AreEqual(-3f, proxyA.MaxDepth, 1e-4f);
        }

        [Test]
        public void 시점2D에서_단단하지_않은_오브젝트는_프록시를_만들지_않는다()
        {
            if (GameLayers.World2D < 0) Assert.Ignore("World2D 레이어가 없습니다");

            var solid = MakeBlock("Solid", Vector3.zero, Vector3.one);
            var glass = MakeBlock("Glass", new Vector3(2f, 0f, 0f), Vector3.one);
            glass.solidIn2D = false;

            var builder = Make("Builder").AddComponent<ProjectionColliderBuilder>();
            builder.Rebuild(new[] { solid, glass });

            Assert.AreEqual(1, builder.Proxies.Count);
            Assert.AreSame(solid, builder.Proxies.First().Source);
        }
    }

    // ----------------------------------------------------------------------
    // T18 전환 검증 겹침 검사
    // ----------------------------------------------------------------------
    public class SwitchValidatorTests : TestWithObjects
    {
        static readonly Vector3 Center = new Vector3(0f, 0.9f, 0f);
        const float Height = 1.8f, Radius = 0.35f, Shrink = 0.05f;
        readonly Collider[] buffer = new Collider[8];

        [Test]
        public void 투영된_벽과_겹치면_감지한다()
        {
            if (GameLayers.World2D < 0) Assert.Ignore("World2D 레이어가 없습니다");
            MakeBlock("Wall", new Vector3(0f, 1f, 5f), new Vector3(1f, 2f, 40f), GameLayers.World2D);
            Physics.SyncTransforms();

            int inside = SwitchValidator.OverlapCapsule(Vector3.zero, Center, Height, Radius, Shrink, GameLayers.Solid2DMask, buffer);
            int away = SwitchValidator.OverlapCapsule(new Vector3(3f, 0f, 0f), Center, Height, Radius, Shrink, GameLayers.Solid2DMask, buffer);

            Assert.Greater(inside, 0);
            Assert.AreEqual(0, away);
        }

        [Test]
        public void 밟고_있는_바닥은_겹침으로_보지_않는다()
        {
            if (GameLayers.World2D < 0) Assert.Ignore("World2D 레이어가 없습니다");
            MakeBlock("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(10f, 1f, 40f), GameLayers.World2D); // 윗면 y = 0
            Physics.SyncTransforms();

            int n = SwitchValidator.OverlapCapsule(new Vector3(0f, 0.02f, 0f), Center, Height, Radius, Shrink, GameLayers.Solid2DMask, buffer);
            Assert.AreEqual(0, n);
        }

        [Test]
        public void 발밑_바닥_검사()
        {
            if (GameLayers.World3D < 0) Assert.Ignore("World3D 레이어가 없습니다");
            MakeBlock("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(4f, 1f, 4f), GameLayers.World3D);
            Physics.SyncTransforms();

            Assert.IsTrue(SwitchValidator.HasGround(new Vector3(0f, 0.02f, 0f), Radius, 0.15f, GameLayers.Solid3DMask));
            Assert.IsFalse(SwitchValidator.HasGround(new Vector3(10f, 0.02f, 0f), Radius, 0.15f, GameLayers.Solid3DMask));
        }
    }

    // ----------------------------------------------------------------------
    // W2 덩굴 (2D 화면 좌표 판정)
    // ----------------------------------------------------------------------
    public class Climbable2DTests : TestWithObjects
    {
        [Test]
        public void 깊이와_관계없이_화면상_겹치면_오를_수_있다()
        {
            var vine = Make("Vine").AddComponent<Climbable2D>();
            vine.transform.position = new Vector3(9.65f, 0f, 0f);
            vine.center = new Vector3(0f, 3f, 0f);
            vine.size = new Vector3(0.7f, 6f, 2f);
            var axis = ProjectionAxis.Default;

            Assert.IsTrue(vine.ContainsProjected(new Vector3(9.63f, 0f, -7f), 0.35f, axis), "깊이가 달라도 화면상 겹치면 O");
            Assert.IsFalse(vine.ContainsProjected(new Vector3(8f, 0f, 0f), 0.35f, axis), "가로로 떨어져 있으면 X");
            Assert.IsFalse(vine.ContainsProjected(new Vector3(9.63f, 6.5f, 0f), 0.35f, axis), "꼭대기보다 위면 X");
        }
    }

    // ----------------------------------------------------------------------
    // H1/H2 2D 전용 위험 (깊이 무시 판정)
    // ----------------------------------------------------------------------
    public class HazardTests
    {
        [Test]
        public void 시점2D에서는_깊이가_달라도_화면상_겹치면_닿은_것이다()
        {
            var hazard = new Bounds(new Vector3(8f, 1.5f, 6.5f), new Vector3(2f, 3f, 3f)); // x 7~9, 깊이 5~8
            var axis = ProjectionAxis.Default;

            Assert.IsTrue(Hazard.Overlaps2D(new Vector3(8f, 0f, -7f), 0.35f, hazard, axis), "깊이 -7이어도 x가 겹치면 닿음");
            Assert.IsTrue(Hazard.Overlaps2D(new Vector3(6.7f, 0f, 0f), 0.35f, hazard, axis), "가장자리 + 반경");
            Assert.IsFalse(Hazard.Overlaps2D(new Vector3(6.5f, 0f, 0f), 0.35f, hazard, axis), "반경보다 멀면 안 닿음");
        }
    }
}
