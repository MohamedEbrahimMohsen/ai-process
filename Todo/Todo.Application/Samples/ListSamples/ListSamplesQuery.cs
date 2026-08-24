using MediatR;

namespace Todo.Application.Samples.ListSamples;

public sealed record ListSamplesQuery(bool ActiveOnly) : IRequest<List<SampleResult>>;
