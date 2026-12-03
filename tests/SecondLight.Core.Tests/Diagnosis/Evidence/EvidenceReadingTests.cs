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
    public void A_cancellation_goes_through_the_reader_s_edge()
    {
        Assert.ThrowsExactly<OperationCanceledException>(() => EvidenceReading.Of<string>(() => throw new OperationCanceledException()));
        Assert.ThrowsExactly<OperationCanceledException>(() => LogReading.Of<string>(LogText.Of("text", _installed), _installed, _ => throw new OperationCanceledException()));
    }

    [TestMethod]
    public async Task An_asynchronous_reader_that_throws_answers_a_failure_and_a_cancellation_goes_through()
    {
        EvidenceReading<string> reading = await EvidenceReading.OfAsync<string>(() => throw new InvalidDataException("bad"));

        Assert.IsInstanceOfType<InvalidDataException>(reading.Failure);
        Assert.AreEqual("read", (await EvidenceReading.OfAsync(() => Task.FromResult("read"))).Evidence);
        _ = await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => EvidenceReading.OfAsync<string>(() => throw new OperationCanceledException()));
    }
}
