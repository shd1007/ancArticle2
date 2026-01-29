// See https://aka.ms/new-console-template for more information
using System.Globalization;
using System;

public class LineData {
    private string line;

    public LineData(string line)
    {
        this.line = line;
        //date,time,sensor,state,person,activ
        var items = line.Split(new string[] { ","}, StringSplitOptions.RemoveEmptyEntries).ToList();
        if (items.Count == 6) {
            var datetimeString = items.ElementAt(0) + " " + items.ElementAt(1);
            try
            {
                var noOfFs = items.ElementAt(1).Trim().Length - 9;
                DateTimeValue = DateTime.ParseExact(datetimeString, $"yyyy-MM-dd HH:mm:ss.{new string('f', noOfFs)}", CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                throw;
            }
            
            //DateTime = datetimeString.Replace("/","_").Replace(" ","_").Replace(":", "_").Replace(".", "_");
            SensorName = items.ElementAt(2).ToLower();
            SensorState = items.ElementAt(3).ToLower();
            if (items.Count == 6) {
                Person = int.Parse(items.ElementAt(4).ToLower());
                ActivityType = int.Parse(items.ElementAt(5).ToLower());
            }
        }
    }
    public bool HasSensorName(string sensorName) {
        return !string.IsNullOrEmpty(SensorName) && string.Equals(SensorName.Trim(), sensorName.Trim(), StringComparison.InvariantCultureIgnoreCase);
    }
    public DateTime DateTimeValue { get; set; }
    public int Person { get; set; }
    public int ActivityType { get; set; }
    public string? SensorName { get; set; }
    public string? SensorState { get; set; }
    public bool IsSensorStateOn { get { return string.Equals(SensorState, "on", StringComparison.InvariantCultureIgnoreCase); } }
}

public class ActivityGroupData
{
    public int ActivityType { get; set; }
    public List<LineData> DataLines { get; set; } = new List<LineData>();
}

public class ActivitySplitData
{
    public ActivityGroupData Group1 { get; set; } = new ActivityGroupData();
    public ActivityGroupData Group2 { get; set; } = new ActivityGroupData();
}