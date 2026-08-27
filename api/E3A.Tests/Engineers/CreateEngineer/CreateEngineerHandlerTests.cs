using Core.Errors;
using Core.Identity.Tokens.CurrentUser;
using E3A.Application.Engineers.CreateEngineer;
using E3A.Application.Exceptions;
using E3A.Application.Options;
using E3A.Domain.Engineers;
using E3A.Tests.Engineers.Shared;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;
using System.Linq.Expressions;
using Xunit;

namespace E3A.Tests.Engineers.CreateEngineer;

public sealed class CreateEngineerHandlerTests
{
    private readonly IEngineerRepository _engineerRepository = Substitute.For<IEngineerRepository>();
    private readonly ICurrentUserService _currentUserService = Substitute.For<ICurrentUserService>();
    private readonly Guid _ownerUserId = Guid.NewGuid();
    private readonly CreateEngineerHandler _sut;

    public CreateEngineerHandlerTests()
    {
        _currentUserService.UserId.Returns(_ownerUserId);
        _sut = new CreateEngineerHandler(_engineerRepository, _currentUserService, Options.Create(new EngineerLimitsOptions { MaxEngineersPerCreator = 2 }));
    }

    [Fact]
    public async Task Handle_ShouldCreateEngineer_WhenSlugIsFreeAndUnderLimit()
    {
        _engineerRepository.CountAsync(Arg.Any<CancellationToken>(), Arg.Any<Expression<Func<Engineer, bool>>>()).Returns(0);
        _engineerRepository.FirstOrDefaultAsync(Arg.Any<Expression<Func<Engineer, bool>>>(), Arg.Any<CancellationToken>(), asNoTracking: true).Returns((Engineer?)null);

        var result = await _sut.Handle(new CreateEngineerCommand(EngineerFactory.DefaultDisplayName, "A backend engineer.", ["dotnet"]), CancellationToken.None);

        result.Slug.Should().Be(EngineerFactory.DefaultSlug);
        result.Status.Should().Be(nameof(EngineerStatus.Draft));
        result.InstallCount.Should().Be(0);
        await _engineerRepository.Received(1).AddAsync(Arg.Any<Engineer>(), Arg.Any<CancellationToken>());
        await _engineerRepository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldThrowUnauthorized_WhenUserIsNotAuthenticated()
    {
        _currentUserService.UserId.Returns((Guid?)null);

        var act = async () => await _sut.Handle(new CreateEngineerCommand(EngineerFactory.DefaultDisplayName, null, []), CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedCoreException>().Where(x => x.ErrorCode == ErrorCodes.UserNotAuthenticated);
        await _engineerRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldThrowBusinessRuleViolation_WhenCreatorReachedTheLimit()
    {
        _engineerRepository.CountAsync(Arg.Any<CancellationToken>(), Arg.Any<Expression<Func<Engineer, bool>>>()).Returns(2);

        var act = async () => await _sut.Handle(new CreateEngineerCommand(EngineerFactory.DefaultDisplayName, null, []), CancellationToken.None);

        await act.Should().ThrowAsync<BusinessRuleViolationCoreException>().Where(x => x.ErrorCode == ErrorCodes.EngineerLimitReached);
        await _engineerRepository.DidNotReceive().AddAsync(Arg.Any<Engineer>(), Arg.Any<CancellationToken>());
        await _engineerRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldThrowConflict_WhenSlugIsAlreadyTaken()
    {
        _engineerRepository.CountAsync(Arg.Any<CancellationToken>(), Arg.Any<Expression<Func<Engineer, bool>>>()).Returns(0);
        _engineerRepository.FirstOrDefaultAsync(Arg.Any<Expression<Func<Engineer, bool>>>(), Arg.Any<CancellationToken>(), asNoTracking: true).Returns(EngineerFactory.Draft(Guid.NewGuid()));

        var act = async () => await _sut.Handle(new CreateEngineerCommand(EngineerFactory.DefaultDisplayName, null, []), CancellationToken.None);

        await act.Should().ThrowAsync<ConflictCoreException>().Where(x => x.ErrorCode == ErrorCodes.EngineerSlugTaken);
        await _engineerRepository.DidNotReceive().AddAsync(Arg.Any<Engineer>(), Arg.Any<CancellationToken>());
        await _engineerRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
