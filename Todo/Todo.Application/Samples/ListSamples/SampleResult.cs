using Todo.Domain.Samples;

namespace Todo.Application.Samples.ListSamples;

public sealed record SampleResult(Guid Id, string Name, string Code, SampleStatus Status);
