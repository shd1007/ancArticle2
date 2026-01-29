// See https://aka.ms/new-console-template for more information
using ConsoleApp1;
using ScottPlot;

// Activity Type to Sensors mapping
var activitySensorMap = new Dictionary<int, List<string>>
{
    { 1, new List<string> { "m17", "m15", "m16"} },
    { 2, new List<string> { "m23", "m01", "m03", "m02", "m08", "m07", "m09", "m06" } },
    { 3, new List<string> { "m07", "m06", "m02", "m03", "m04", "m01", "m23", "m05"} },
    { 4, new List<string> { "m08", "m09", "m07", "m10", "m11", "m06"} },
    { 5, new List<string> { "m06", "m09", "m07" } },
    { 6, new List<string> { "m51", "m23", "m01", "m07", "m08", "m15", "m17", "m09", "m16", "m19", "m18", "m02", "m03", "m05", "m14", "m21", "m22", "m06", "m11", "m10", "m13"} },
    { 7, new List<string> { "m18", "m51", "m17", "m16", "m15", "m19"} },
    { 8, new List<string> { "m13", "m14", "m11", "m09", "m08" } },
    { 9, new List<string> { "m14", "m13", "m09"} },
    { 10, new List<string> { "m16", "m17", "m15", "m18"} },
    { 11, new List<string> { "m17", "m16", "m13", "m15", "m14", "m18", "m09", "m08", "m07" } },
    { 12, new List<string> { "m08", "m07", "m06" } },
    { 13, new List<string> { "m06", "m02", "m01", "m14", "m13", "m11", "m10", "m15", "m07", "m08", "m09", "m21", "m03" } },
    { 14, new List<string> { "m18", "m17", "m15", "m16", "m13", "m14", "m51", "m09", "m19" } },
    { 15, new List<string> { "m01", "m23", "m07", "m08", "m14", "m15", "m17", "m16", "m18", "m19", "m21", "m22", "m13", "m51", "m09" } }
};

Console.WriteLine("Setup");

// IMPORTANT:
// 1. Download a GGUF model (e.g., from Hugging Face). Recommended: Phi-4-GGUF or Llama-3.2-3B-Instruct-GGUF with Q4_K_M quantization.
// 2. Place the model in the 'models' directory inside the 'ConsoleApp1' project folder.
//string modelRelativePath = Path.Combine("models", "Phi-3-mini-4k-instruct-q4.gguf");
//string modelRelativePath = Path.Combine("models", "Llama-3.2-1B-Instruct-Q8_0.gguf");
//string modelRelativePath = Path.Combine("models", "mistral-1L-tiny-Q8_0.gguf");
//string modelRelativePath = Path.Combine("models", "qwen2.5-0.5b-instruct-q5_0.gguf");
string modelRelativePath = Path.Combine("models", "Llama-3.2-3B-Instruct-Q4_K_M.gguf");
//string modelRelativePath = Path.Combine("models", "Meta-Llama-3.1-8B-Instruct-Q4_K_M.gguf");
string modelPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, modelRelativePath);

async Task MainAsync()
{
    try
    {
        Console.WriteLine("Loading model...");
        // Use a larger context size to support larger input prompts
        ReasoningEngine.Instance.LoadModel(modelPath, contextSize: 8192, gpuLayers: 99);
        Console.WriteLine("Model loaded.");     

        var activityGroups = await ProcessDataAsync(ReasoningEngine.Instance);
        GetTotalAccuracyAndConfusinMatrix(activityGroups);

    }
    catch (FileNotFoundException ex)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine("MODEL FILE NOT FOUND:");
        Console.WriteLine(ex.Message);
        Console.ResetColor();
    }
    catch (Exception ex)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"An unexpected error occurred: {ex.Message}");
        Console.ResetColor();
    }
    finally
    {
        ReasoningEngine.ShutDown();
        Console.WriteLine("All work done. Engine shut down.");
    }
}

void GetTotalAccuracyAndConfusinMatrix(List<ActivityGroup> activityGroups)
{
    if (activityGroups == null || !activityGroups.Any())
    {
        Console.WriteLine("No activity groups to analyze.");
        return;
    }

    // 1. Calculate overall accuracy
    double totalAccuracy = activityGroups.Sum(ag => ag.CalculatedAccuracy);
    double overallAccuracy = totalAccuracy / activityGroups.Count;

    Console.WriteLine($"\n--- Overall Performance ---");
    Console.WriteLine($"Overall Accuracy: {overallAccuracy:F2}% across {activityGroups.Count} activity groups.");
    Console.WriteLine("---------------------------\n");

    // 2. Build Confusion Matrix
    var activityLabels = activitySensorMap.Keys.OrderBy(k => k).ToList();
    var confusionMatrix = new Dictionary<int, Dictionary<int, int>>();
    foreach (var label in activityLabels)
    {
        confusionMatrix[label] = new Dictionary<int, int>();
        foreach (var innerLabel in activityLabels)
        {
            confusionMatrix[label][innerLabel] = 0;
        }
    }

    foreach (var group in activityGroups)
    {
        var trueActivities = group.ValidationActivities.Distinct().ToList();
        var predictedActivities = new[] { group.Prediction.ActivityId1, group.Prediction.ActivityId2 }
            .Where(id => id.HasValue)
            .Select(id => id.Value)
            .Distinct()
            .ToList();

        if (!trueActivities.Any())
        {
            continue; // Cannot evaluate if there's no ground truth
        }

        var correctPredictions = trueActivities.Intersect(predictedActivities).ToList();
        var falseNegatives = trueActivities.Except(predictedActivities).ToList();
        var falsePositives = predictedActivities.Except(trueActivities).ToList();

        // Increment for correct predictions (True Positives)
        foreach (var correct in correctPredictions)
        {
            if (confusionMatrix.ContainsKey(correct) && confusionMatrix[correct].ContainsKey(correct))
            {
                confusionMatrix[correct][correct]++;
            }
        }

        // Map false negatives to false positives to log confusions
        for (int i = 0; i < Math.Min(falseNegatives.Count, falsePositives.Count); i++)
        {
            var fn = falseNegatives[i];
            var fp = falsePositives[i];
            if (confusionMatrix.ContainsKey(fn) && confusionMatrix[fn].ContainsKey(fp))
            {
                confusionMatrix[fn][fp]++;
            }
        }
    }

    // 3. Print Confusion Matrix
    Console.WriteLine("--- Confusion Matrix ---");
    Console.WriteLine("Rows: True Labels, Columns: Predicted Labels\n");

    // Header
    Console.Write("T/P |");
    foreach (var label in activityLabels)
    {
        Console.Write($"{label,4}|");
    }
    Console.WriteLine();
    Console.WriteLine(new string('-', 5 + activityLabels.Count * 5));

    // Rows
    foreach (var trueLabel in activityLabels)
    {
        Console.Write($"{trueLabel,-4}|");
        foreach (var predLabel in activityLabels)
        {
            var value = confusionMatrix[trueLabel][predLabel];
            // Highlight diagonal (correct predictions) vs. off-diagonal (confusions)
            if (trueLabel == predLabel)
            {
                Console.ForegroundColor = ConsoleColor.Green;
            }
            else if (value > 0)
            {
                Console.ForegroundColor = ConsoleColor.Red;
            }
            Console.Write($"{value,4}");
            Console.ResetColor();
            Console.Write("|");
        }
        Console.WriteLine();
    }
    Console.WriteLine("---------------------------\n");
}

// At the end of your file (or in Main), call MainAsync and wait for completion:
MainAsync().GetAwaiter().GetResult();


async Task<List<ActivityGroup>> ProcessDataAsync(ReasoningEngine engine) {
    //ExportActivitiesFile(data);

    Console.WriteLine("Start");
    var windowTimeInSeconds = 200;
    string logFileName = $"logRun3_nonSlidingWindow_size{windowTimeInSeconds}s_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
    string logFilePath = Path.Combine(Directory.GetCurrentDirectory(), logFileName);
    File.Create(logFilePath).Dispose();
    var dataPath = "D:\\development\\AncDataProcessor\\data2\\P01-all-Copy.csv";
    
    string TargetImgFolder = $"img_points_YaxisBased_window_{windowTimeInSeconds}_seconds";

    var activityGroups = GetActivityGroups(windowTimeInSeconds, dataPath);

    // Process each activity group with LLM reasoning
    for (int index = 0; index < activityGroups.Count; index++)
    {
        var activityGroup = activityGroups[index];
        
        Console.ForegroundColor = ConsoleColor.Yellow;
        var groupIndexInfo = $"Processing activity group {index + 1} of {activityGroups.Count}";
        Console.WriteLine(groupIndexInfo);
        Console.ResetColor();
        
        try
        {
            // Populate validation activities from labeled ground truth
            activityGroup.PopulateValidationActivities();

            // Create prompt from extracted features
            var promptConstruction = new PromptConstruction();
            promptConstruction.Populate(activityGroup);

            // Get LLM prediction
            var prediction = await engine.GetActivityReasoning(promptConstruction);

            // Save prediction to activity group
            activityGroup.Prediction = prediction;

            // Score the prediction accuracy
            var predictionSummary = activityGroup.GetPredictionSummary();

            var groupPredictionResult = $"Activity Group Prediction: Activity1={prediction.ActivityId1}, Activity2={prediction.ActivityId2}, Conf1={prediction.Confidence1}, Conf2={prediction.Confidence2}";
            var groupAccuracy = $"Accuracy: {predictionSummary}";
            Console.WriteLine(groupPredictionResult);
            Console.WriteLine(groupAccuracy);

            var serializedGroupData = activityGroup.SerializeActivityGroupData();
            var logText = $"{groupIndexInfo}{Environment.NewLine}{groupPredictionResult}{Environment.NewLine}{groupAccuracy}{Environment.NewLine}{serializedGroupData}{Environment.NewLine}{activityGroup.Prediction.FullResponse} {Environment.NewLine}";
            File.AppendAllText(logFilePath, logText);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error processing activity group: {ex.Message}");            
        }     
    }
    Console.WriteLine("all work done");
    return activityGroups;
}


List<ActivityGroup> GetActivityGroups(int windowTimeInSeconds, string dataPath ) {
    var activityGroups = new List<ActivityGroup>();
    var data = ProcessFile(dataPath);//.OrderBy(x=> x.DateTimeValue);
    var activityGroup = new List<LineData>();
    DateTime groupStart = new DateTime();
    var oneLinerCount = 0;
 
    var listOfActivities = new List<List<string?>>();

    for (int i = 0; i < data.Count; i++)
    {
        var lineData1 = data[i];
        activityGroup.Clear();
        activityGroup.Add(lineData1);
        groupStart = lineData1.DateTimeValue;
        if (i + 1 < data.Count)
        {
            for (int j = i + 1; j < data.Count; j++)
            {
                var lineData = data[j];
                bool inRange = Math.Abs((lineData.DateTimeValue - groupStart).TotalSeconds) < windowTimeInSeconds;
                if (inRange)
                {
                    activityGroup.Add(lineData);
                }
                else
                {
                    if (activityGroup.Count >= 2)
                    {
                        string persons = string.Join(" ", activityGroup.Select(x => x.Person).OrderBy(x => x).Distinct());
                        string activities = string.Join("_", activityGroup.Select(x => x.ActivityType).OrderBy(x => x).Distinct());
                        var orderedData = activityGroup.OrderBy(x => x.DateTimeValue);
                        var activityGroupRecord = new ActivityGroup();                        
                        activityGroupRecord.LineDatas.AddRange(activityGroup);
                        activityGroupRecord.PopulateActivityFeatures();
                        activityGroups.Add(activityGroupRecord);
                        i = j;
                    }
                    else
                    {
                        oneLinerCount++;
                    }

                    break;
                }
            }
        }
    }
    return activityGroups;
}

/*
ActivitySplitData SplitDataWithActivities(List<LineData> data)
{
    var result = new ActivitySplitData();

    // Get distinct sensors ordered by DateTimeValue where IsSensorStateOn
    var activeSensorsOrdered = data
        .Where(x => x.IsSensorStateOn)
        .OrderBy(x => x.DateTimeValue)
        .Select(x => x.SensorName.ToLower())
        .Distinct()
        .ToList();

    // Get distinct sensors without ordering
    var activeSensorsUnordered = data
        .Where(x => x.IsSensorStateOn)
        .Select(x => x.SensorName.ToLower())
        .Distinct()
        .ToList();

    // Phase 1: Try to split into two categories using ordered sensors (sequence-based matching)
    result = AttemptTwoCategorySplitOrdered(data, activeSensorsOrdered);
    if (result.Group1.DataLines.Count > 0 && result.Group2.DataLines.Count > 0)
        return result;

    // Phase 2: Try to split into two categories (membership-based matching)
    result = AttemptTwoCategorySplit(data, activeSensorsOrdered);
    if (result.Group1.DataLines.Count > 0 && result.Group2.DataLines.Count > 0)
        return result;

    // Phase 3: Try one category using ordered sensors (sequence-based matching)
    result = AttemptOneCategorySplitOrdered(data, activeSensorsOrdered);
    if (result.Group1.DataLines.Count > 0 && result.Group2.DataLines.Count > 0)
        return result;

    // Phase 4: Try one category (membership-based matching)
    result = AttemptOneCategorySplit(data, activeSensorsOrdered);
    if (result.Group1.DataLines.Count > 0 && result.Group2.DataLines.Count > 0)
        return result;

    // No valid split found
    return new ActivitySplitData();
}
*/

/*
ActivitySplitData AttemptTwoCategorySplit(List<LineData> data, List<string> activeSensors)
{
    var result = new ActivitySplitData();

    // Calculate match scores for each activity type (count of matching sensors)
    var matchScores = new Dictionary<int, int>();
    foreach (var activityType in activitySensorMap.Keys)
    {
        var activitySensors = activitySensorMap[activityType].Select(s => s.ToLower()).ToHashSet();
        var matchCount = activeSensors.Count(s => activitySensors.Contains(s));
        matchScores[activityType] = matchCount;  // Include all activities, even with 0 matches
    }

    // Sort by match score descending and take top 2
    var sortedMatches = matchScores.OrderByDescending(x => x.Value).ToList();
    
    if (sortedMatches.Count < 2)
        return result;  // Need at least 2 activities to split
    
    var topActivity1 = sortedMatches[0].Key;
    var topActivity2 = sortedMatches[1].Key;
    
    var sensors1 = new HashSet<string>(activitySensorMap[topActivity1].Select(s => s.ToLower()));
    var sensors2 = new HashSet<string>(activitySensorMap[topActivity2].Select(s => s.ToLower()));
    
    var group1 = new List<LineData>();
    var group2 = new List<LineData>();
    
    foreach (var item in data)
    {
        var sensorLower = item.SensorName?.ToLower() ?? string.Empty;
        var isInGroup1 = item.IsSensorStateOn && sensors1.Contains(sensorLower);
        var isInGroup2 = item.IsSensorStateOn && sensors2.Contains(sensorLower);
        
        if (isInGroup1 && !isInGroup2)
            group1.Add(item);
        else if (isInGroup2 && !isInGroup1)
            group2.Add(item);
        else if (isInGroup1 && isInGroup2)
            group1.Add(item); // Assign overlap to group1
        else
            group2.Add(item); // Assign non-matching to group2
    }
    
    result.Group1.DataLines = group1;
    result.Group1.ActivityType = topActivity1;
    result.Group2.DataLines = group2;
    result.Group2.ActivityType = topActivity2;
    
    return result;
}
*/

/*
ActivitySplitData AttemptTwoCategorySplitOrdered(List<LineData> data, List<string> activeSensorsOrdered)
{
    var result = new ActivitySplitData();

    // Calculate match scores based on ordered sequence matching
    var matchScores = new Dictionary<int, int>();
    foreach (var activityType in activitySensorMap.Keys)
    {
        var activitySensorsList = activitySensorMap[activityType].Select(s => s.ToLower()).ToList();
        var orderScore = CalculateOrderedMatchScore(activeSensorsOrdered, activitySensorsList);
        matchScores[activityType] = orderScore;  // Include all activities, even with 0 score
    }

    // Sort by match score descending and take top 2
    var sortedMatches = matchScores.OrderByDescending(x => x.Value).ToList();
    
    if (sortedMatches.Count < 2)
        return result;  // Need at least 2 activities to split
    
    var topActivity1 = sortedMatches[0].Key;
    var topActivity2 = sortedMatches[1].Key;
    
    var sensors1 = new HashSet<string>(activitySensorMap[topActivity1].Select(s => s.ToLower()));
    var sensors2 = new HashSet<string>(activitySensorMap[topActivity2].Select(s => s.ToLower()));
    
    var group1 = new List<LineData>();
    var group2 = new List<LineData>();
    
    foreach (var item in data)
    {
        var sensorLower = item.SensorName?.ToLower() ?? string.Empty;
        var isInGroup1 = item.IsSensorStateOn && sensors1.Contains(sensorLower);
        var isInGroup2 = item.IsSensorStateOn && sensors2.Contains(sensorLower);
        
        if (isInGroup1 && !isInGroup2)
            group1.Add(item);
        else if (isInGroup2 && !isInGroup1)
            group2.Add(item);
        else if (isInGroup1 && isInGroup2)
            group1.Add(item); // Assign overlap to group1
        else
            group2.Add(item); // Assign non-matching to group2
    }
    
    result.Group1.DataLines = group1;
    result.Group1.ActivityType = topActivity1;
    result.Group2.DataLines = group2;
    result.Group2.ActivityType = topActivity2;
    
    return result;
}
*/

int CalculateOrderedMatchScore(List<string> activeSensorsOrdered, List<string> activitySensorsList)
{
    // Calculate longest common subsequence (LCS) with order consideration
    // This gives more weight to sensors that appear in the correct sequence order
    int maxConsecutiveMatch = 0;
    int currentConsecutiveMatch = 0;
    int activityIndex = 0;

    foreach (var activeSensor in activeSensorsOrdered)
    {
        bool found = false;
        // Look for this sensor in the activity's sensors starting from activityIndex
        for (int i = activityIndex; i < activitySensorsList.Count; i++)
        {
            if (activeSensor == activitySensorsList[i])
            {
                currentConsecutiveMatch++;
                activityIndex = i + 1;
                found = true;
                maxConsecutiveMatch = Math.Max(maxConsecutiveMatch, currentConsecutiveMatch);
                break;
            }
        }
        
        if (!found)
        {
            currentConsecutiveMatch = 0;
            activityIndex = 0;
        }
    }

    return maxConsecutiveMatch;
}

/*
ActivitySplitData AttemptOneCategorySplitOrdered(List<LineData> data, List<string> activeSensorsOrdered)
{
    var result = new ActivitySplitData();

    // Calculate match scores based on ordered sequence matching
    var matchScores = new Dictionary<int, int>();
    foreach (var activityType in activitySensorMap.Keys)
    {
        var activitySensorsList = activitySensorMap[activityType].Select(s => s.ToLower()).ToList();
        var orderScore = CalculateOrderedMatchScore(activeSensorsOrdered, activitySensorsList);
        matchScores[activityType] = orderScore;  // Include all activities, even with 0 score
    }

    if (matchScores.Count == 0)
        return result;

    // Sort by match score descending and pick the top activity
    var sortedMatches = matchScores.OrderByDescending(x => x.Value).ToList();
    var topActivity = sortedMatches[0].Key;
    var sensors = new HashSet<string>(activitySensorMap[topActivity].Select(s => s.ToLower()));
    
    var group1 = new List<LineData>();
    var group2 = new List<LineData>();
    
    foreach (var item in data)
    {
        if (item.IsSensorStateOn && sensors.Contains(item.SensorName?.ToLower() ?? string.Empty))
            group1.Add(item);
        else
            group2.Add(item);
    }
    
    result.Group1.DataLines = group1;
    result.Group1.ActivityType = topActivity;
    result.Group2.DataLines = group2;
    
    return result;
}
*/

/*
ActivitySplitData AttemptOneCategorySplit(List<LineData> data, List<string> activeSensors)
{
    var result = new ActivitySplitData();

    // Calculate match scores for each activity type (count of matching sensors)
    var matchScores = new Dictionary<int, int>();
    foreach (var activityType in activitySensorMap.Keys)
    {
        var activitySensors = activitySensorMap[activityType].Select(s => s.ToLower()).ToHashSet();
        var matchCount = activeSensors.Count(s => activitySensors.Contains(s));
        matchScores[activityType] = matchCount;  // Include all activities, even with 0 matches
    }

    if (matchScores.Count == 0)
        return result;

    // Sort by match score descending and pick the top activity
    var sortedMatches = matchScores.OrderByDescending(x => x.Value).ToList();
    var topActivity = sortedMatches[0].Key;
    var sensors = new HashSet<string>(activitySensorMap[topActivity].Select(s => s.ToLower()));
    
    var group1 = new List<LineData>();
    var group2 = new List<LineData>();
    
    foreach (var item in data)
    {
        if (item.IsSensorStateOn && item.SensorName != null && sensors.Contains(item.SensorName.ToLower()))
            group1.Add(item);
        else
            group2.Add(item);
    }
    
    result.Group1.DataLines = group1;
    result.Group1.ActivityType = topActivity;
    result.Group2.DataLines = group2;
    
    return result;
}
*/

/*
void ExportActivitiesFile(List<LineData> data) {

    var groupedData = data.GroupBy(x => new { x.Person, x.ActivityType }).Select(x => new
    {
        ActivityType = x.Key.ActivityType,
        Person = x.Key.Person,
        Items = x.Where(x => x.IsSensorStateOn).OrderBy(x => x.DateTimeValue).DistinctBy(x => x.SensorName).OrderBy(x => x.DateTimeValue).Select(x => x.SensorName),
    }).OrderBy(x => x.ActivityType);

    // Write groupedData to a text file
    using (var writer = new System.IO.StreamWriter("groupedData_output.txt"))
    {
        writer.WriteLine("Activity Type | Person | Sensors");
        writer.WriteLine(new string('-', 80));

        foreach (var group in groupedData)
        {
            var sensors = string.Join(", ", group.Items);
            writer.WriteLine($"{group.ActivityType} | {group.Person} | {sensors}");
        }
    }
    Console.WriteLine("GroupedData written to groupedData_output.txt");
}
*/




List<LineData> ProcessFile(string path)
{
    List<LineData> data = new List<LineData>();
    foreach (string line in System.IO.File.ReadLines(path))
    {
        var lineData = new LineData(line);
        data.Add(lineData);
    }
    return data;
}

/*
List<Point> GetPoints(List<LineData> lineDatas)
{
    var points = new List<Point>();

    foreach (LineData lineData in lineDatas)
    {
        if (lineData.HasSensorName("M04") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 0 });
        }
        if (lineData.HasSensorName("M03") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 0 });
        }
        if (lineData.HasSensorName("M02") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 0 });
        }
        if (lineData.HasSensorName("M26") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 0 });
        }
        if (lineData.HasSensorName("M25") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 0 });
        }
        if (lineData.HasSensorName("M01") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 3 });
        }
        if (lineData.HasSensorName("M23") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 3 });
        }
        if (lineData.HasSensorName("M22") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 3 });
        }
        if (lineData.HasSensorName("M21") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 3 });
        }
        if (lineData.HasSensorName("M24") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 3 });
        }
        if (lineData.HasSensorName("M05") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 4 });
        }
        if (lineData.HasSensorName("M06") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 4 });
        }
        if (lineData.HasSensorName("M07") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 4 });
        }
        if (lineData.HasSensorName("D12") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 5 });
        }
        if (lineData.HasSensorName("M08") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 6 });
        }
        if (lineData.HasSensorName("D09") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 6 });
        }
        if (lineData.HasSensorName("D10") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 6 });
        }
        if (lineData.HasSensorName("M19") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 6 });
        }
        if (lineData.HasSensorName("M20") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 6 });
        }
        if (lineData.HasSensorName("M10") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 7 });
        }
        if (lineData.HasSensorName("M09") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 7 });
        }
        if (lineData.HasSensorName("M15") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 8 });
        }
        if (lineData.HasSensorName("M16") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 8 });
        }
        if (lineData.HasSensorName("M17") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 8 });
        }
        if (lineData.HasSensorName("M18") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 8 });
        }
        if (lineData.HasSensorName("D11") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 8 });
        }
        if (lineData.HasSensorName("M12") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 10 });
        }
        if (lineData.HasSensorName("M13") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 10 });
        }
        if (lineData.HasSensorName("M14") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 10 });
        }
        if (lineData.HasSensorName("M51") && lineData.IsSensorStateOn)
        {
            points.Add(new Point() { X = 0, Y = 10 });
        }

    }
    return points;
}
*/