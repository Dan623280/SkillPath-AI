namespace ComplaintsAPI.Domain.Complaints;

public static class ComplaintStatuses
{
    public const string Received = "Recibida";
    public const string Classified = "Clasificada";

    public static bool CanClassify(string status) => status is Received or Classified;
}
