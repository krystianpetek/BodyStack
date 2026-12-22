using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Fitatu;
using BodyStack.Server.Integrations.Fitatu;

namespace BodyStack.Server.Application.Fitatu;

public sealed class FitatuGetDayUseCase
{
    private readonly IFitatuSessionRepository _sessions;
    private readonly IFitatuClient _fitatuClient;
    private readonly FitatuDayPlanTotalsCalculator _calculator;

    public FitatuGetDayUseCase(
        IFitatuSessionRepository sessions,
        IFitatuClient fitatuClient,
        FitatuDayPlanTotalsCalculator calculator)
    {
        _sessions = sessions;
        _fitatuClient = fitatuClient;
        _calculator = calculator;
    }

    public IObservable<DayComputedResult> Execute(DateOnly date, CancellationToken cancellationToken = default)
    {
        return Observable.Create<DayComputedResult>(async (observer, ct) =>
        {
            var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, ct);
            
            try
            {
                var session = await _sessions.GetLatestAsync(linkedCts.Token);

                if (session is null)
                {
                    throw new FitatuSessionNotFoundException(null);
                }

                using var subscription = _fitatuClient.GetDietAndActivityPlanDayAsync(session.FitatuUserId, date, session.Token, linkedCts.Token)
                    .Select(json => _calculator.Compute(json))
                    .Subscribe(
                        result => observer.OnNext(result),
                        error =>
                        {
                            if (error is UnauthorizedIntegrationException)
                            {
                                RefreshAndRetryAsync(session, date, observer, linkedCts.Token)
                                    .ContinueWith(t =>
                                    {
                                        if (t.IsFaulted)
                                            observer.OnError(t.Exception!.InnerException ?? t.Exception);
                                    }, TaskContinuationOptions.ExecuteSynchronously);
                            }
                            else
                            {
                                observer.OnError(error);
                            }
                        },
                        () => observer.OnCompleted());
                
                try
                {
                    await Task.Delay(Timeout.Infinite, linkedCts.Token);
                }
                catch (OperationCanceledException)
                {
                }
            }
            catch (OperationCanceledException)
            {
                observer.OnCompleted();
            }
            catch (Exception ex)
            {
                observer.OnError(ex);
            }
            finally
            {
                linkedCts.Dispose();
            }

            return Disposable.Empty;
        });
    }

    private async Task RefreshAndRetryAsync(
        FitatuSessionDto session,
        DateOnly date,
        IObserver<DayComputedResult> observer,
        CancellationToken cancellationToken)
    {
        var loginResult = await _fitatuClient.RefreshTokenAsync(
            session.FitatuUserId, session.RefreshToken, cancellationToken)
            .FirstAsync().ToTask(cancellationToken);

        await _sessions.UpsertAsync(
            session.FitatuUserId, loginResult.Token, loginResult.RefreshToken, cancellationToken);

        var refreshedSession = session with
        {
            Token = loginResult.Token,
            RefreshToken = loginResult.RefreshToken
        };

        _fitatuClient.GetDietAndActivityPlanDayAsync(
            refreshedSession.FitatuUserId, date, refreshedSession.Token, cancellationToken)
            .Select(json => _calculator.Compute(json))
            .Subscribe(
                result => observer.OnNext(result),
                error => observer.OnError(error),
                () => observer.OnCompleted());
    }

    public async Task<DayComputedResult> ExecuteAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var session = await _sessions.GetLatestAsync(cancellationToken)
            ?? throw new FitatuSessionNotFoundException(null);

        try
        {
            return await FetchDayDataAsync(session.FitatuUserId, date, session.Token, cancellationToken);
        }
        catch (UnauthorizedIntegrationException)
        {
            var loginResult = await _fitatuClient.RefreshTokenAsync(
                session.FitatuUserId, session.RefreshToken, cancellationToken)
                .FirstAsync().ToTask(cancellationToken);

            await _sessions.UpsertAsync(
                session.FitatuUserId, loginResult.Token, loginResult.RefreshToken, cancellationToken);

            return await FetchDayDataAsync(
                session.FitatuUserId, date, loginResult.Token, cancellationToken);
        }
    }

    private async Task<DayComputedResult> FetchDayDataAsync(
        string userId, DateOnly date, string token, CancellationToken cancellationToken)
    {
        var json = await _fitatuClient.GetDietAndActivityPlanDayAsync(userId, date, token, cancellationToken)
            .FirstAsync().ToTask(cancellationToken);
        return _calculator.Compute(json);
    }
}