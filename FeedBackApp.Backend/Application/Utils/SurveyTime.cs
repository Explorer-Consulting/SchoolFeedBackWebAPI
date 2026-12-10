namespace Application.Utils
{
    public static class SurveyTime
    {
        private static readonly TimeZoneInfo SurveyTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Bucharest");

        public static DateTime NormalizeStart(DateTime value)
        {
            return NormalizeBoundary(value, isEndDate: false);
        }

        public static DateTime NormalizeEnd(DateTime value)
        {
            return NormalizeBoundary(value, isEndDate: true);
        }

        public static DateTime GetBucharestDate(DateTime utcValue)
        {
            return TimeZoneInfo
                .ConvertTimeFromUtc(utcValue, SurveyTimeZone)
                .Date;
        }

        private static DateTime NormalizeBoundary(
            DateTime value,
            bool isEndDate)
        {
            // Missing dates are handled by validation.
            if (value == default)
            {
                return value;
            }

            // Preserve instants already supplied with timezone information.
            if (value.Kind != DateTimeKind.Unspecified)
            {
                return value.ToUniversalTime();
            }

            // A date without timezone information means a Bucharest day.
            var localBoundary = DateTime.SpecifyKind(
                value.Date,
                DateTimeKind.Unspecified);

            if (isEndDate)
            {
                localBoundary = localBoundary
                    .AddHours(23)
                    .AddMinutes(59)
                    .AddSeconds(59)
                    .AddMilliseconds(999);
            }

            return TimeZoneInfo.ConvertTimeToUtc(
                localBoundary,
                SurveyTimeZone);
        }
    }
}
