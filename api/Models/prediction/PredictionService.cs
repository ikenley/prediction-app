using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PredictionApi.Models;

namespace PredictionApi.Models
{
    public class PredictionService : IPredictionService
    {

        private readonly ISharedPredictionService _sharedPredictionService;
        private IUserService _userService;
        private readonly IReminderScheduler _reminderScheduler;
        private readonly DataContext _dataContext;

        public PredictionService(
            DataContext dataContext,
            ISharedPredictionService sharedPredictionService,
            IUserService userService,
            IReminderScheduler reminderScheduler
        )
        {
            this._dataContext = dataContext;
            this._sharedPredictionService = sharedPredictionService;
            this._userService = userService;
            this._reminderScheduler = reminderScheduler;
        }

        public async Task<Prediction> CreateAsync(string userId, Prediction prediction)
        {
            Console.WriteLine($"Creating prediction for userId={userId}");

            var p = new Prediction();
            p.Id = Guid.NewGuid();
            p.UserId = userId;
            p.Name = prediction.Name;
            p.Probability = prediction.Probability;
            p.RevisitOn = prediction.RevisitOn.Date;
            p.IsTrue = null;
            p.Description = prediction.Description;
            p.CreatedOn = DateTime.Now;
            p.LastUpdated = DateTime.Now;
            p.CanShare = prediction.CanShare;

            this._dataContext.Add(p);
            await this._dataContext.SaveChangesAsync();
            await this._reminderScheduler.ScheduleAsync(p);

            return p;
        }

        public async Task<Prediction> GetByIdAsync(string userId, Guid id, bool includeSharedPredictions)
        {
            var prediction = await this._dataContext.Predictions.FindAsync(id);

            if (!prediction.CanShare && prediction.UserId != userId)
            {
                throw new UnauthorizedAccessException("Unauthorized access to prediction");
            }

            if (prediction.CanShare && includeSharedPredictions)
            {
                prediction.SharedPredictions = await this._sharedPredictionService.GetByPredictionIdAsync(prediction.Id);
            }

            return prediction;
        }

        public async Task<List<Prediction>> GetByUserIdAsync(string userId)
        {
            var predictions = await this._dataContext.Predictions
                .AsNoTracking()
                .Where(p => p.UserId == userId)
                .ToListAsync();

            predictions = predictions.OrderByDescending(r => r.CreatedOn).ToList();
            return predictions;
        }

        public async Task<Prediction> UpdateAsync(string userId, Prediction prediction)
        {
            var p = await GetOwnedByIdAsync(userId, prediction.Id);

            p.Name = prediction.Name;
            p.Probability = prediction.Probability;
            p.RevisitOn = prediction.RevisitOn.Date;
            p.IsTrue = prediction.IsTrue;
            p.Description = prediction.Description;
            p.LastUpdated = DateTime.Now;

            await this._dataContext.SaveChangesAsync();
            await this._reminderScheduler.ScheduleAsync(p);

            return p;
        }

        public async Task DeleteAsync(string userId, Guid id)
        {
            var prediction = await GetOwnedByIdAsync(userId, id);
            this._dataContext.Predictions.Remove(prediction);
            await this._dataContext.SaveChangesAsync();
            await this._reminderScheduler.CancelAsync(id);
        }

        /// <summary>
        /// Gets a prediction to modify. Unlike GetByIdAsync, sharing doesn't grant access: only the owner has it.
        /// </summary>
        private async Task<Prediction> GetOwnedByIdAsync(string userId, Guid id)
        {
            var prediction = await GetByIdAsync(userId, id, false);

            if (prediction.UserId != userId)
            {
                throw new UnauthorizedAccessException("Only the owner can modify a prediction");
            }

            return prediction;
        }
    }
}