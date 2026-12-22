// テストどうしが影響しないよう、1件ごとにクラスを作り直す。クラスどうしは同時に動かす
[assembly: FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
[assembly: Parallelizable(ParallelScope.Fixtures)]
