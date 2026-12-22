using NUnit.Framework;
using UnityEngine;

public class PlantSimulationTests
{
    private GameObject feederGo;
    private GameObject crusherGo;
    private GameObject conveyorGo;

    private FeederNode feeder;
    private CrusherNode crusher;
    private ConveyorNode conveyor;

    [SetUp]
    public void SetUp()
    {
        feederGo = new GameObject("TestFeeder");
        crusherGo = new GameObject("TestCrusher");
        conveyorGo = new GameObject("TestConveyor");

        feeder = feederGo.AddComponent<FeederNode>();
        crusher = crusherGo.AddComponent<CrusherNode>();
        conveyor = conveyorGo.AddComponent<ConveyorNode>();

        feeder.Connect(crusher);
        crusher.Connect(feeder, conveyor);
        conveyor.Connect(feeder, crusher);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(feederGo);
        Object.DestroyImmediate(crusherGo);
        Object.DestroyImmediate(conveyorGo);
    }

    [Test]
    public void CrusherCannotStartWhenConveyorIsStopped()
    {
        bool blocked = false;
        crusher.OnInterlockBlocked += (_, __) => blocked = true;

        bool started = crusher.RequestStart(out string feedback);

        Assert.IsFalse(started);
        Assert.IsTrue(blocked);
        Assert.AreEqual(EquipmentState.Stopped, crusher.State);
        Assert.IsNotEmpty(feedback);
    }

    [Test]
    public void FeederCannotStartWhenCrusherIsStopped()
    {
        bool blocked = false;
        feeder.OnInterlockBlocked += (_, __) => blocked = true;

        bool started = feeder.RequestStart(out string feedback);

        Assert.IsFalse(started);
        Assert.IsTrue(blocked);
        Assert.AreEqual(EquipmentState.Stopped, feeder.State);
        Assert.IsNotEmpty(feedback);
    }

    [Test]
    public void ClearJamBlockedWhileUpstreamRunning()
    {
        conveyor.InitializeRunning();
        crusher.InitializeRunning();
        feeder.InitializeRunning();
        conveyor.TriggerJam();

        int unsafeCount = 0;
        conveyor.OnUnsafeClearAttempt += (_, __) => unsafeCount++;

        Assert.IsFalse(conveyor.TryClearJam(out _));
        Assert.IsTrue(conveyor.IsJammed);
        Assert.AreEqual(1, unsafeCount);

        feeder.RequestStop(out _);
        Assert.IsFalse(conveyor.TryClearJam(out _));
        Assert.IsTrue(conveyor.IsJammed);
        Assert.AreEqual(2, unsafeCount);
    }

    [Test]
    public void ClearJamSucceedsWhenUpstreamStopped()
    {
        conveyor.InitializeRunning();
        crusher.InitializeRunning();
        feeder.InitializeRunning();
        conveyor.TriggerJam();

        feeder.RequestStop(out _);
        crusher.RequestStop(out _);

        bool clearedEvent = false;
        conveyor.OnJamCleared += _ => clearedEvent = true;

        bool cleared = conveyor.TryClearJam(out _);

        Assert.IsTrue(cleared);
        Assert.IsFalse(conveyor.IsJammed);
        Assert.IsTrue(clearedEvent);
    }

    [Test]
    public void ConveyorFaultResetBlockedWhileJammedThenSucceedsOnceCleared()
    {
        conveyor.InitializeRunning();
        crusher.InitializeRunning();
        feeder.InitializeRunning();
        conveyor.TriggerJam();

        Assert.IsFalse(conveyor.RequestFaultReset(out _));
        Assert.AreEqual(EquipmentState.Faulted, conveyor.State);
        Assert.IsTrue(conveyor.IsFaultLatched);

        feeder.RequestStop(out _);
        crusher.RequestStop(out _);
        Assert.IsTrue(conveyor.TryClearJam(out _));

        bool reset = conveyor.RequestFaultReset(out _);

        Assert.IsTrue(reset);
        Assert.AreEqual(EquipmentState.Stopped, conveyor.State);
        Assert.IsFalse(conveyor.IsFaultLatched);
    }

    [Test]
    public void FullRestartSucceedsInOrder()
    {
        Assert.IsTrue(conveyor.RequestStart(out _));
        conveyor.Tick(2.5f);
        Assert.AreEqual(EquipmentState.Running, conveyor.State);

        Assert.IsTrue(crusher.RequestStart(out _));
        crusher.Tick(2.5f);
        Assert.AreEqual(EquipmentState.Running, crusher.State);

        Assert.IsTrue(feeder.RequestStart(out _));
        feeder.Tick(2.5f);
        Assert.AreEqual(EquipmentState.Running, feeder.State);
    }

    [Test]
    public void CrusherChuteOverloadEscalatesWhenConveyorJammedAndUpstreamRunning()
    {
        conveyor.InitializeRunning();
        crusher.InitializeRunning();
        feeder.InitializeRunning();

        float baselineChute = crusher.ChuteLevelPct;
        float baselineAmps = crusher.MotorAmps;
        float baselineVib = crusher.VibrationMmS;

        bool overflowFired = false;
        crusher.OnChuteOverflow += _ => overflowFired = true;

        conveyor.TriggerJam();

        for (int i = 0; i < 4; i++)
        {
            feeder.Tick(1f);
            crusher.Tick(1f);
        }

        Assert.Greater(crusher.ChuteLevelPct, baselineChute);
        Assert.Greater(crusher.MotorAmps, baselineAmps);
        Assert.Greater(crusher.VibrationMmS, baselineVib);

        for (int i = 0; i < 25; i++)
        {
            feeder.Tick(1f);
            crusher.Tick(1f);
        }

        Assert.GreaterOrEqual(crusher.ChuteLevelPct, 100f);
        Assert.IsTrue(crusher.HasOverflowed);
        Assert.AreEqual(EquipmentState.Faulted, crusher.State);
        Assert.IsTrue(overflowFired);
    }

    [Test]
    public void CrusherOverheatBlocksResetWhileHotOrFeederRunning()
    {
        conveyor.InitializeRunning();
        crusher.InitializeRunning();
        feeder.InitializeRunning();

        int prematureCount = 0;
        crusher.OnPrematureResetAttempt += (_, __) => prematureCount++;

        crusher.TriggerOverheat();
        Assert.IsTrue(crusher.IsOverheated);
        Assert.AreEqual(EquipmentState.Faulted, crusher.State);
        Assert.Greater(crusher.MotorTempC, CrusherNode.SafeResetTempC);

        Assert.IsFalse(crusher.RequestFaultReset(out string feederMsg));
        Assert.IsTrue(feederMsg.Contains("Stop Feeder"));
        Assert.AreEqual(1, prematureCount);

        crusher.Tick(2f);
        Assert.GreaterOrEqual(crusher.MotorTempC, 95f);

        feeder.RequestStop(out _);
        Assert.IsFalse(crusher.RequestFaultReset(out string hotMsg));
        Assert.IsTrue(hotMsg.Contains("too hot"));
        Assert.AreEqual(2, prematureCount);
        Assert.IsTrue(crusher.IsOverheated);
    }

    [Test]
    public void CrusherOverheatCoolsAndResetsWhenFeederStoppedAndConveyorRunning()
    {
        conveyor.InitializeRunning();
        crusher.InitializeRunning();
        feeder.InitializeRunning();

        crusher.TriggerOverheat();
        feeder.RequestStop(out _);

        for (int i = 0; i < 5; i++)
            crusher.Tick(1f);

        Assert.LessOrEqual(crusher.MotorTempC, CrusherNode.SafeResetTempC);

        bool reset = crusher.RequestFaultReset(out _);
        Assert.IsTrue(reset);
        Assert.IsFalse(crusher.IsOverheated);
        Assert.AreEqual(EquipmentState.Stopped, crusher.State);

        Assert.IsTrue(crusher.RequestStart(out _));
        crusher.Tick(2.5f);
        Assert.AreEqual(EquipmentState.Running, crusher.State);

        Assert.IsTrue(feeder.RequestStart(out _));
        feeder.Tick(2.5f);
        Assert.AreEqual(EquipmentState.Running, feeder.State);
    }

    [Test]
    public void CrusherOverheatCoolsSlowerWhenConveyorStopped()
    {
        conveyor.InitializeRunning();
        crusher.InitializeRunning();
        feeder.InitializeRunning();

        crusher.TriggerOverheat();
        feeder.RequestStop(out _);
        conveyor.RequestStop(out _);

        for (int i = 0; i < 5; i++)
            crusher.Tick(1f);

        Assert.Greater(crusher.MotorTempC, CrusherNode.SafeResetTempC);
        Assert.IsFalse(crusher.RequestFaultReset(out _));
    }
}
