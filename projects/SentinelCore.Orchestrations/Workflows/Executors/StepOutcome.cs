// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         StepOutcome.cs
// Author: Kyle L. Crowder
// Build Num:  120221



namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     The single value an executor handler returns.
/// </summary>
/// <remarks>
///     <para>
///         The envelope in <see cref="SentinelExecutorBase" /> performs all egress on the handler's behalf.
///         A <see cref="Continue" /> outcome sends exactly one payload along the executor's outgoing edges and
///         may yield one operator-visible notice; a <see cref="Halt" /> outcome sends nothing and may yield
///         one notice. Handlers therefore cannot double-send, cannot forget to send, and cannot route an
///         error notice as work.
///     </para>
///     <para>
///         A notice is plain text, not a message: the envelope owns message construction, stamping and
///         routing, so a handler cannot accidentally shape a routable value out of operator text.
///     </para>
///     <para>
///         Faults, timeouts and null input resolve to a halt in the envelope, so a fallback is never a
///         payload. This is what keeps operator-facing text out of the graph.
///     </para>
/// </remarks>
/// <typeparam name="T">The payload type carried along the executor's outgoing edges.</typeparam>
public sealed class StepOutcome<T>
{



    private StepOutcome(bool isContinue, T? payload, string? notice)
    {
        IsContinue = isContinue;
        Payload = payload;
        Notice = notice;
    }





    /// <summary>
    ///     Gets a value indicating whether the payload crosses the graph.
    /// </summary>
    public bool IsContinue { get; }





    /// <summary>
    ///     Gets the payload to send.
    /// </summary>
    /// <value>The payload, non-null exactly when <see cref="IsContinue" /> is <see langword="true" />.</value>
    public T? Payload { get; }





    /// <summary>
    ///     Gets the optional operator-visible notice text.
    /// </summary>
    /// <value>The notice text to yield, or <see langword="null" />.</value>
    public string? Notice { get; }








    /// <summary>
    ///     Continues the graph with <paramref name="payload" />.
    /// </summary>
    /// <param name="payload">The value to send on the executor's outgoing edges. Must not be <see langword="null" />.</param>
    /// <param name="notice">An optional operator-visible notice to yield.</param>
    /// <returns>A continue outcome.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="payload" /> is <see langword="null" />.</exception>
    public static StepOutcome<T> Continue(T payload, string? notice = null)
    {
        ArgumentNullException.ThrowIfNull(payload, nameof(payload));
        return new(true, payload, notice);
    }








    /// <summary>
    ///     Halts the branch.
    /// </summary>
    /// <param name="notice">The operator-visible notice, if any.</param>
    /// <returns>A halt outcome. Nothing is sent; only <paramref name="notice" /> may reach the operator.</returns>
    public static StepOutcome<T> Halt(string? notice = null)
    {
        return new(false, default, notice);
    }




}
