using SecondLight.Core.Diagnosis.Evidence;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>A reader's exception is caught at its edge and answered as a reader failure; a cancellation goes through.</summary>
[TestClass]
public sealed class EvidenceReadingTests
{
    private static readonly DateTimeOffset _installed = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void A_reader_that_throws_answers_a_failure()
    {
        var reading = EvidenceReading.Of<string>(() => throw new InvalidDataException("bad"));

        Assert.IsNull(reading.Evidence);
        Assert.IsInstanceOfType<InvalidDataException>(reading.Failure);
        Assert.AreEqual("read", EvidenceReading.Of(() => "read").Evidence);
    }

    [TestMethod]
    public void A_log_reader_that_throws_answers_a_failure_with_the_log_s_facts()
    {
        var reading = LogReading.Of<string>(LogText.Of("text", _installed.AddHours(-1)), _installed, _ => throw new FormatException());

        Assert.AreEqual(LogState.Read, reading.State);
        Assert.IsNull(reading.Evidence);
        Assert.IsInstanceOfType<FormatException>(reading.Failure);
        Assert.IsTrue(reading.Stale);
    }

    [TestMethod]
    public void A_cancellation_goes_through_the_reader_s_edge()
    {
        Assert.ThrowsExactly<OperationCanceledException>(() => EvidenceReading.Of<string>(() => throw new OperationCanceledException()));
        Assert.ThrowsExactly<OperationCanceledException>(() => LogReading.Of<string>(LogText.Of("text", _installed), _installed, _ => throw new OperationCanceledException()));
    }

    [TestMethod]
    public void A_log_that_was_not_read_is_not_handed_to_the_reader() =>
        Assert.AreEqual(LogState.Unreadable, LogReading.Of<string>(LogText.Refused, _installed, _ => throw new InvalidOperationException()).State);
}
