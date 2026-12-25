using System;

namespace PredictionApi.Models
{
    /// <summary>EventBridge Scheduler settings. The values are set by Terraform.</summary>
    public class ReminderSchedulerOptions
    {
        public string GroupName { get; set; }
        public string TargetArn { get; set; }
        public string RoleArn { get; set; }
        public string DeadLetterArn { get; set; }

        /// <summary>False when running locally, where no reminders are scheduled.</summary>
        public bool IsConfigured =>
            !string.IsNullOrEmpty(GroupName)
            && !string.IsNullOrEmpty(TargetArn)
            && !string.IsNullOrEmpty(RoleArn)
            && !string.IsNullOrEmpty(DeadLetterArn);

        public static ReminderSchedulerOptions FromEnvironment() => new ReminderSchedulerOptions
        {
            GroupName = Environment.GetEnvironmentVariable("SCHEDULER_GROUP_NAME"),
            TargetArn = Environment.GetEnvironmentVariable("SCHEDULER_TARGET_ARN"),
            RoleArn = Environment.GetEnvironmentVariable("SCHEDULER_ROLE_ARN"),
            DeadLetterArn = Environment.GetEnvironmentVariable("SCHEDULER_DLQ_ARN"),
        };
    }
}
