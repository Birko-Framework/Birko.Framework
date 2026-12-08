namespace Birko.AI.Resilience.Configuration
{
    public class CostTrackingConfiguration
    {
        public bool Enabled { get; set; } = true;
        public List<ProviderPricing> Pricing { get; set; } = new();
        public BudgetConfiguration Budget { get; set; } = new();
    }

    public class ProviderPricing
    {
        public string Provider { get; set; } = "";
        public string Model { get; set; } = "*";
        public double InputPricePerMillionTokens { get; set; }
        public double OutputPricePerMillionTokens { get; set; }
    }

    public class BudgetConfiguration
    {
        public double DailyBudgetUsd { get; set; } = 0;
        public double MonthlyBudgetUsd { get; set; } = 0;
        public double ProjectBudgetUsd { get; set; } = 0;

        /// <summary>
        /// A budget for one task, in USD; 0 means none (TASK-1078, for DraCode's TASK-027). <b>Information for the host, not
        /// enforced:</b> <c>CostTrackingService.CheckBudgetAsync</c> does not read it. A host compares it with
        /// <c>GetTaskSpendAsync</c> itself, for example to tell an agent what its task has left. Bound from
        /// <c>CostTracking:Budget</c> like the others.
        /// </summary>
        public double TaskBudgetUsd { get; set; } = 0;
        public double WarningThresholdPercent { get; set; } = 80;
    }
}
