using System;
using System.Threading.Tasks;

namespace PredictionApi.Models
{
    /// <summary>
    /// Manages the one-time reminder that is emailed when a prediction is due to be revisited.
    /// Failures are logged rather than thrown, so they never fail a request whose
    /// database write has already been committed.
    /// </summary>
    public interface IReminderScheduler
    {
        /// <summary>
        /// Creates or replaces the prediction's reminder. Removes it if the reminder time has passed.
        /// </summary>
        Task ScheduleAsync(Prediction prediction);

        /// <summary>Removes the prediction's reminder, if there is one.</summary>
        Task CancelAsync(Guid predictionId);
    }
}
