using System;
using Kartes.desktop;

class Program
{
    static void Main()
    {
        try
        {
            var result = OfflineGeocoder.GetScoredCandidates("Ελευθερίου Βενιζέλου", "Αμπελόκηποι", "");
            Console.WriteLine($"Total candidates: {result.Candidates.Count}");
            foreach (var cand in result.Candidates)
            {
                Console.WriteLine($"Candidate: {cand.Name} in {cand.District} (PC: {cand.Postcode}) -> Score: {cand.Score} | Lat/Lng: ({cand.Latitude}, {cand.Longitude})");
            }
            
            Console.WriteLine("\nRejected Log:");
            foreach (var log in result.RejectedLog)
            {
                Console.WriteLine(log);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.ToString());
        }
    }
}
