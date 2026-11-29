using System;
using System.Collections.Generic;

namespace ImagineQuest.Student
{
    public sealed class StudentPower
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public int CrystalCost { get; }
        public bool OncePerSchoolYear { get; }

        public StudentPower(string id, string name, string description, int cost, bool annual = false)
        {
            Id = id; Name = name; Description = description; CrystalCost = cost; OncePerSchoolYear = annual;
        }
    }

    [Serializable]
    public sealed class LocalPowerUse
    {
        public string requestId, powerId;
        public int crystalCost, schoolYear;
        public long unixSeconds;
    }

    public static class StudentPowerCatalog
    {
        public static readonly IReadOnlyList<StudentPower> All = Array.AsReadOnly(new[] {
            new StudentPower("lunch", "Lunch Power", "Leave class five minutes early for lunch, as permitted by your teacher.", 10),
            new StudentPower("evaluation", "Evaluation Power", "Ask your teacher for a clue on one evaluation question.", 20),
            new StudentPower("report-card", "Report Card Power", "Your teacher removes your lowest semester mark. Once per school year.", 50, true)
        });

        public static StudentPower Find(string id)
        {
            foreach (var power in All) if (power.Id == id) return power;
            throw new ArgumentException("Choose an available power.");
        }

        public static int SchoolYear(DateTime date) => date.Month >= 9 ? date.Year : date.Year - 1;

        public static string UnavailableReason(StudentPower power, long crystals, IEnumerable<LocalPowerUse> uses, DateTime now)
        {
            if (power.OncePerSchoolYear)
                foreach (var use in uses)
                    if (use.powerId == power.Id && use.schoolYear == SchoolYear(now))
                        return "Used this school year";
            if (crystals < power.CrystalCost) return "Need " + (power.CrystalCost - crystals) + " more crystals";
            return null;
        }
    }
}
