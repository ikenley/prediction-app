using System;
using System.Globalization;
using System.Text.Json;
using System.Threading.Tasks;
using Amazon.Scheduler;
using Amazon.Scheduler.Model;
using Microsoft.Extensions.Logging;

namespace PredictionApi.Models
{
    /// <summary>
    /// Schedules reminders with EventBridge Scheduler. Each prediction has at most one
    /// schedule, named after its ID, which deletes itself after it fires.
    /// </summary>
    public class ReminderScheduler : IReminderScheduler
    {
        /// <summary>Reminders are sent at 10:00 UTC on the revisit date.</summary>
        private static readonly TimeSpan ReminderTimeUtc = TimeSpan.FromHours(10);

        private readonly IAmazonScheduler _client;
        private readonly ReminderSchedulerOptions _options;
        private readonly ILogger<ReminderScheduler> _logger;

        public ReminderScheduler(
            IAmazonScheduler client,
            ReminderSchedulerOptions options,
            ILogger<ReminderScheduler> logger
        )
        {
            this._client = client;
            this._options = options;
            this._logger = logger;
        }

        public async Task ScheduleAsync(Prediction prediction)
        {
            var remindAt = prediction.RevisitOn.Date + ReminderTimeUtc;
            if (remindAt <= DateTime.UtcNow)
            {
                await CancelAsync(prediction.Id);
                return;
            }

            if (!IsConfigured(prediction.Id))
            {
                return;
            }

            try
            {
                await CreateOrUpdateAsync(prediction, remindAt);
            }
            catch (Exception ex)
            {
                this._logger.LogError(ex, "Failed to schedule reminder for predictionId={PredictionId}", prediction.Id);
            }
        }

        public async Task CancelAsync(Guid predictionId)
        {
            if (!IsConfigured(predictionId))
            {
                return;
            }

            try
            {
                await this._client.DeleteScheduleAsync(new DeleteScheduleRequest
                {
                    Name = predictionId.ToString(),
                    GroupName = this._options.GroupName,
                });
            }
            catch (ResourceNotFoundException)
            {
                // Never scheduled, or it has already fired.
            }
            catch (Exception ex)
            {
                this._logger.LogError(ex, "Failed to cancel reminder for predictionId={PredictionId}", predictionId);
            }
        }

        private async Task CreateOrUpdateAsync(Prediction prediction, DateTime remindAt)
        {
            var name = prediction.Id.ToString();
            var expression = $"at({remindAt.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)})";
            var target = BuildTarget(prediction);

            try
            {
                await this._client.CreateScheduleAsync(new CreateScheduleRequest
                {
                    Name = name,
                    GroupName = this._options.GroupName,
                    ScheduleExpression = expression,
                    ScheduleExpressionTimezone = "UTC",
                    FlexibleTimeWindow = new FlexibleTimeWindow { Mode = FlexibleTimeWindowMode.OFF },
                    ActionAfterCompletion = ActionAfterCompletion.DELETE,
                    Target = target,
                });
            }
            catch (ConflictException)
            {
                // Already scheduled. An update replaces every field, so all of them must be sent.
                await this._client.UpdateScheduleAsync(new UpdateScheduleRequest
                {
                    Name = name,
                    GroupName = this._options.GroupName,
                    ScheduleExpression = expression,
                    ScheduleExpressionTimezone = "UTC",
                    FlexibleTimeWindow = new FlexibleTimeWindow { Mode = FlexibleTimeWindowMode.OFF },
                    ActionAfterCompletion = ActionAfterCompletion.DELETE,
                    Target = target,
                });
            }
        }

        /// <summary>
        /// The input carries everything the reminder Lambda needs from the prediction,
        /// so sending a reminder doesn't wake the Aurora cluster.
        /// </summary>
        private Target BuildTarget(Prediction prediction) => new Target
        {
            Arn = this._options.TargetArn,
            RoleArn = this._options.RoleArn,
            Input = JsonSerializer.Serialize(new
            {
                id = prediction.Id,
                name = prediction.Name,
                user_id = prediction.UserId,
            }),
            DeadLetterConfig = new DeadLetterConfig { Arn = this._options.DeadLetterArn },
        };

        private bool IsConfigured(Guid predictionId)
        {
            if (!this._options.IsConfigured)
            {
                this._logger.LogWarning(
                    "SCHEDULER_* variables are not set. Skipping reminder for predictionId={PredictionId}", predictionId);
            }

            return this._options.IsConfigured;
        }
    }
}
