using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Xml;

namespace ConsoleApp1
{
    public class ActivityGroup
    {
        public double CalculatedAccuracy { get {return (double)ScorePredictionValue["Accuracy"];} }

        public Dictionary<string, object> ScorePredictionValue  { get; set; }

        public ActivityPrediction Prediction { get; set; } = new ActivityPrediction();
        public List<LineData> LineDatas { get; set; } = new List<LineData>();
        public ExtractedFetures ExtractedFetures { get; set; } = new ExtractedFetures();
        
        /// <summary>
        /// Ground truth activities extracted from labeled LineDatas.
        /// Contains all distinct activity IDs present in this observation window.
        /// </summary>
        public List<int> ValidationActivities { get; set; } = new List<int>();


        public int ValidationActivitiesCount { get { return ValidationActivities.Count(); } }
        public void PopulateActivityFeatures()
        {
            if (LineDatas == null || LineDatas.Count == 0)
                return;

            // Filter only active sensors (IsSensorStateOn)
            var activeSensorData = LineDatas.Where(x => x.IsSensorStateOn).ToList();
            
            if (activeSensorData.Count == 0)
                return;

            // Calculate activity duration
            var minTime = LineDatas.Min(x => x.DateTimeValue);
            var maxTime = LineDatas.Max(x => x.DateTimeValue);
            ExtractedFetures.ActivityDurationSeconds = (maxTime - minTime).TotalSeconds;

            // Extract sensor information
            ExtractedFetures.TotalSensorActivations = activeSensorData.Count;
            ExtractedFetures.DistinctSensorsCount = activeSensorData.Select(x => x.SensorName?.ToLower()).Distinct().Count();

            // Categorize sensors and build feature lists
            foreach (var lineData in activeSensorData)
            {
                var sensorName = lineData.SensorName?.ToLower() ?? "";
                ExtractedFetures.SensorTypesDetected.Add(sensorName);
                ExtractedFetures.SensorActivationSequence.Add(sensorName);

                // Categorize sensor type
                if (sensorName.StartsWith("m"))
                {
                    // Motion sensor (M01-M51)
                    ExtractedFetures.MotionSensors.Add(sensorName);
                    ExtractedFetures.MotionSensorActivationCount++;
                    CategorizeMotionSensorRoom(sensorName, ExtractedFetures);
                }
                else if (sensorName.StartsWith("d"))
                {
                    // Door/appliance sensor (D01-D12)
                    ExtractedFetures.DoorSensors.Add(sensorName);
                    ExtractedFetures.DoorSensorActivationCount++;
                    CategorizeDoorSensor(sensorName, ExtractedFetures);
                }
                else if (sensorName.StartsWith("i"))
                {
                    // Item sensor (I01-I08)
                    ExtractedFetures.ItemSensors.Add(sensorName);
                    ExtractedFetures.ItemSensorActivationCount++;
                    ExtractedFetures.HasItemRetrieval = true;
                }
                else if (sensorName.StartsWith("ad"))
                {
                    // Analog sensor (water, burner)
                    ExtractedFetures.AnalogSensors.Add(sensorName);
                    ExtractedFetures.HasWaterActivity = true;
                    ExtractedFetures.HasApplianceActivity = true;
                }
                else if (sensorName.StartsWith("l"))
                {
                    // Light/electrical sensor
                    ExtractedFetures.LightSensors.Add(sensorName);
                }
                else if (sensorName.StartsWith("p"))
                {
                    // Phone usage sensor
                    ExtractedFetures.ItemSensors.Add(sensorName);
                }
                else if (sensorName.StartsWith("t"))
                {
                    // Temperature sensor
                    ExtractedFetures.AnalogSensors.Add(sensorName);
                }
            }

            // Determine activity patterns based on motion density and distribution
            DetermineActivityPatterns();

            // Calculate frequency
            if (ExtractedFetures.ActivityDurationSeconds > 0)
            {
                ExtractedFetures.MotionFrequencyPerMinute = (ExtractedFetures.MotionSensorActivationCount / ExtractedFetures.ActivityDurationSeconds) * 60;
            }

            // Determine room transitions (boundary sensors)
            DetermineRoomTransitions();

            // Detect appliance usage patterns
            DetectAppliancePatterns();

            // Detect tool-related activities
            DetectToolActivity();

            // ====== SPATIO-TEMPORAL PATTERN ANALYSIS ======
            
            // Calculate spatial coverage
            ExtractedFetures.SpatialCoverageMotionSensorCount = ExtractedFetures.MotionSensors.Count;
            ExtractedFetures.RoomCount = ExtractedFetures.RoomsInvolved.Count;

            // Calculate temporal gap statistics
            CalculateTemporalGapStatistics();

            // Detect sensor co-occurrence patterns
            DetectSensorCoOccurrencePatterns();

            // Analyze sequence complexity
            AnalyzeSequenceComplexity();

            // Determine temporal pattern type (continuous, bursty, sparse)
            DetermineTemporalPatternType();

            // Identify retrieval-return patterns
            IdentifyRetrievalReturnPattern();

            // Count room re-entries
            CountRoomReEntries();

            // Count boundary crossings
            CountBoundaryCrossings();

            // Detect back-and-forth transitions
            DetectBackAndForthTransitions();

            // Calculate activation density ratio
            if (ExtractedFetures.DistinctSensorsCount > 0)
            {
                ExtractedFetures.ActivationDensityRatio = (double)ExtractedFetures.TotalSensorActivations / ExtractedFetures.DistinctSensorsCount;
            }

            // ====== PARTIAL ACTIVITY & MULTI-PERSON ANALYSIS ======

            // Detect partial activity patterns (truncated windows)
            DetectPartialActivityPatterns();
        }

        /// <summary>
        /// Populates ValidationActivities with all distinct activities from labeled LineDatas.
        /// Should be called before scoring predictions.
        /// </summary>
        public void PopulateValidationActivities()
        {
            if (LineDatas == null || LineDatas.Count == 0)
                return;

            // Extract distinct activity types from LineDatas and convert to integers
            var distinctActivities = LineDatas
            .Where(x => x.IsSensorStateOn)
                .Select(x => x.ActivityType).Distinct().ToList();

            ValidationActivities = distinctActivities;
        }

        /// <summary>
        /// Scores the activity prediction accuracy by comparing predicted activities
        /// against the ground truth ValidationActivities.
        /// 
        /// Returns: Dictionary with metrics:
        /// - "Accuracy": % of predicted activities that match ground truth
        /// - "PrimaryMatch": Whether Activity1 matches any validation activity
        /// - "SecondaryMatch": Whether Activity2 matches any validation activity
        /// - "MatchCount": Number of predicted activities that matched
        /// - "ValidationCount": Total ground truth activities
        /// - "PredictionCount": Total predicted activities
        /// </summary>
        public Dictionary<string, object> ScorePrediction()
        {
            var scores = new Dictionary<string, object>();

            if (ValidationActivities == null || ValidationActivities.Count == 0)
            {
                scores["Accuracy"] = 0.0;
                scores["PrimaryMatch"] = false;
                scores["SecondaryMatch"] = false;
                scores["MatchCount"] = 0;
                scores["ValidationCount"] = 0;
                scores["PredictionCount"] = 0;
                scores["Error"] = "No validation activities available";
                return scores;
            }

            // Get predicted activities (filter out nulls)
            var predictedActivities = new List<int?> { Prediction?.ActivityId1, Prediction?.ActivityId2 }
                .Where(x => x.HasValue)
                .Select(x => x.Value)
                .ToList();

            // Score each component
            int? activity1 = Prediction?.ActivityId1;
            var primaryMatch = activity1.HasValue && ValidationActivities.Contains(activity1.Value);
            int? activity2 = Prediction?.ActivityId2;
            var secondaryMatch = activity2.HasValue && ValidationActivities.Contains(activity2.Value);

            // Count matches
            var matchCount = predictedActivities.Count(p => ValidationActivities.Contains(p));

            // Calculate accuracy: (matches / max(predicted, validation)) * 100
            double accuracy;
            // Special case: if there is only one ground-truth activity and it was matched by at least one prediction,
            // treat this as full accuracy (100%) even if multiple predictions were made.
            if (ValidationActivities.Count == 1 && matchCount == 1)
            {
                accuracy = 100.0;
            }
            else
            {
                var denominator = Math.Max(predictedActivities.Count, ValidationActivities.Count);
                accuracy = denominator > 0 ? (matchCount / (double)denominator) * 100.0 : 0.0;
            }

            scores["Accuracy"] = accuracy;
            scores["PrimaryMatch"] = primaryMatch;
            scores["SecondaryMatch"] = secondaryMatch;
            scores["MatchCount"] = matchCount;
            scores["ValidationCount"] = ValidationActivities.Count;
            scores["PredictionCount"] = predictedActivities.Count;
            scores["ValidationActivities"] = string.Join(",", ValidationActivities);
            scores["PredictedActivities"] = string.Join(",", predictedActivities.Count > 0 ? predictedActivities : new List<int> { 0 });
            scores["Confidence1"] = Prediction?.Confidence1 ?? 0;
            scores["Confidence2"] = Prediction?.Confidence2 ?? 0;

            return scores;
        }

        /// <summary>
        /// Returns a formatted summary of prediction accuracy.
        /// </summary>
        public string GetPredictionSummary()
        {
            var scores = ScorePrediction();
            ScorePredictionValue = scores;
            if (scores.ContainsKey("Error"))
            {
                return $"Error: {scores["Error"]}";
            }

            var accuracy = (double)scores["Accuracy"];
            var primaryMatch = (bool)scores["PrimaryMatch"];
            var secondaryMatch = (bool)scores["SecondaryMatch"];
            var matchCount = (int)scores["MatchCount"];
            var valCount = (int)scores["ValidationCount"];
            var predCount = (int)scores["PredictionCount"];

            return $"Accuracy: {accuracy:F1}% | Primary: {(primaryMatch ? "✓" : "✗")} | Secondary: {(secondaryMatch ? "✓" : "✗")} | " +
                   $"Matches: {matchCount}/{valCount} | Predictions: {predCount} | " +
                   $"Ground Truth: {scores["ValidationActivities"]} | Predicted: {scores["PredictedActivities"]}";
        }

        private void CalculateTemporalGapStatistics()
        {
            if (LineDatas == null || LineDatas.Count < 2)
                return;

            var sortedData = LineDatas.OrderBy(x => x.DateTimeValue).ToList();
            var gaps = new List<double>();

            for (int i = 1; i < sortedData.Count; i++)
            {
                var gap = (sortedData[i].DateTimeValue - sortedData[i - 1].DateTimeValue).TotalSeconds;
                gaps.Add(gap);
            }

            if (gaps.Count > 0)
            {
                ExtractedFetures.MaximumTemporalGapSeconds = gaps.Max();
                ExtractedFetures.AverageTemporalGapSeconds = gaps.Average();

                // Contiguity threshold: if average gap is small (< 2 seconds), consider it contiguous
                ExtractedFetures.IsTemporallyContiguous = ExtractedFetures.AverageTemporalGapSeconds < 2.0;
            }
        }

        private void DetectSensorCoOccurrencePatterns()
        {
            var activeSensorData = LineDatas.Where(x => x.IsSensorStateOn).OrderBy(x => x.DateTimeValue).ToList();
            var windowSize = 2.0; // seconds, co-occurrence window
            var detectedPatterns = new HashSet<string>();

            for (int i = 0; i < activeSensorData.Count; i++)
            {
                var baseSensor = activeSensorData[i].SensorName?.ToLower() ?? "";
                var baseType = GetSensorType(baseSensor);

                // Look for sensors within the time window
                for (int j = i + 1; j < activeSensorData.Count; j++)
                {
                    var timeDiff = (activeSensorData[j].DateTimeValue - activeSensorData[i].DateTimeValue).TotalSeconds;
                    if (timeDiff > windowSize)
                        break;

                    var otherSensor = activeSensorData[j].SensorName?.ToLower() ?? "";
                    var otherType = GetSensorType(otherSensor);

                    if (baseType != otherType)
                    {
                        var pattern = $"{baseType}+{otherType}";
                        detectedPatterns.Add(pattern);

                        // Track specific co-occurrence types
                        if ((baseType == "Door" && otherType == "Motion") || (baseType == "Motion" && otherType == "Door"))
                        {
                            ExtractedFetures.HasDoorMotionCoOccurrence = true;
                        }
                        if ((baseType == "Door" && otherType == "Item") || (baseType == "Item" && otherType == "Door"))
                        {
                            ExtractedFetures.HasDoorItemCoOccurrence = true;
                        }
                        if ((baseType == "Motion" && otherType == "Item") || (baseType == "Item" && otherType == "Motion"))
                        {
                            ExtractedFetures.HasMotionItemCoOccurrence = true;
                        }
                        if ((baseType == "Motion" && (otherType == "Appliance" || otherType == "Water")) || 
                            ((baseType == "Appliance" || baseType == "Water") && otherType == "Motion"))
                        {
                            ExtractedFetures.HasMotionApplianceCoOccurrence = true;
                        }
                    }
                }
            }

            ExtractedFetures.SensorCoOccurrencePatterns = detectedPatterns.ToList();
            ExtractedFetures.CoOccurrencePatternCount = detectedPatterns.Count;
        }

        private void AnalyzeSequenceComplexity()
        {
            if (ExtractedFetures.SensorActivationSequence.Count < 2)
                return;

            var transitionSet = new HashSet<string>();
            for (int i = 1; i < ExtractedFetures.SensorActivationSequence.Count; i++)
            {
                var from = ExtractedFetures.SensorActivationSequence[i - 1];
                var to = ExtractedFetures.SensorActivationSequence[i];
                if (from != to)
                {
                    transitionSet.Add($"{from}→{to}");
                }
            }

            ExtractedFetures.SequenceComplexity = transitionSet.Count;
        }

        private void DetermineTemporalPatternType()
        {
            if (ExtractedFetures.ActivityDurationSeconds <= 0)
                return;

            var averageGap = ExtractedFetures.AverageTemporalGapSeconds;

            if (averageGap < 0.5)
            {
                ExtractedFetures.TemporalPatternType = "Continuous";
            }
            else if (averageGap < 2.0)
            {
                ExtractedFetures.TemporalPatternType = "Bursty";
            }
            else
            {
                ExtractedFetures.TemporalPatternType = "Sparse";
            }
        }

        private void IdentifyRetrievalReturnPattern()
        {
            // Retrieval-return: door opens (item absent) → item appears → door closes (item absent again)
            // Look for pattern: Door activation followed by Item activation, then Door again
            if (ExtractedFetures.DoorSensorActivationCount >= 2 && ExtractedFetures.ItemSensorActivationCount > 0)
            {
                ExtractedFetures.HasRetrievalReturnPattern = true;
            }
        }

        private void CountRoomReEntries()
        {
            var activeSensorData = LineDatas.Where(x => x.IsSensorStateOn).OrderBy(x => x.DateTimeValue).ToList();
            var roomSequence = new List<string>();

            for (int i = 0; i < activeSensorData.Count; i++)
            {
                var sensor = activeSensorData[i].SensorName?.ToLower() ?? "";
                if (sensor.StartsWith("m"))
                {
                    var room = GetRoomFromMotionSensor(sensor);
                    if (!string.IsNullOrEmpty(room))
                    {
                        roomSequence.Add(room);
                    }
                }
            }

            if (roomSequence.Count == 0)
                return;

            // Count re-entries: consecutive different rooms, then returning to earlier room
            for (int i = 2; i < roomSequence.Count; i++)
            {
                if (roomSequence[i] == roomSequence[i - 2] && roomSequence[i] != roomSequence[i - 1])
                {
                    ExtractedFetures.RoomRe_EntryCount++;
                }
            }

            // Identify start and end rooms
            if (roomSequence.Count > 0)
            {
                ExtractedFetures.StartRoom = roomSequence[0];
                ExtractedFetures.EndRoom = roomSequence[roomSequence.Count - 1];
            }
        }

        private void CountBoundaryCrossings()
        {
            var boundaryMotionSensors = new[] { "m19", "m01", "m02", "m13", "m24", "m26" };
            var count = 0;

            foreach (var sensor in ExtractedFetures.MotionSensors)
            {
                if (boundaryMotionSensors.Contains(sensor))
                {
                    var activations = LineDatas.Count(x => x.IsSensorStateOn && x.SensorName?.ToLower() == sensor);
                    count += activations;
                }
            }

            ExtractedFetures.BoundaryCrossingCount = count;
        }

        private void DetectConcurrencyPatterns()
        {
            if (ExtractedFetures.PersonCount <= 1)
                return;

            // Check for simultaneous motion in different rooms
            var timeWindow = 5.0; // seconds
            var activeSensorData = LineDatas.Where(x => x.IsSensorStateOn).OrderBy(x => x.DateTimeValue).ToList();

            for (int i = 0; i < activeSensorData.Count; i++)
            {
                var baseSensor = activeSensorData[i].SensorName?.ToLower() ?? "";
                if (!baseSensor.StartsWith("m"))
                    continue;

                var baseRoom = GetRoomFromMotionSensor(baseSensor);
                if (string.IsNullOrEmpty(baseRoom))
                    continue;

                // Look for motion in different room within time window
                for (int j = i + 1; j < activeSensorData.Count; j++)
                {
                    var timeDiff = (activeSensorData[j].DateTimeValue - activeSensorData[i].DateTimeValue).TotalSeconds;
                    if (timeDiff > timeWindow)
                        break;

                    var otherSensor = activeSensorData[j].SensorName?.ToLower() ?? "";
                    if (!otherSensor.StartsWith("m"))
                        continue;

                    var otherRoom = GetRoomFromMotionSensor(otherSensor);
                    if (!string.IsNullOrEmpty(otherRoom) && otherRoom != baseRoom)
                    {
                        ExtractedFetures.HasConcurrentMotionInDifferentRooms = true;
                        return;
                    }
                }
            }
        }

        private void DetectBackAndForthTransitions()
        {
            var activeSensorData = LineDatas.Where(x => x.IsSensorStateOn).OrderBy(x => x.DateTimeValue).ToList();
            var roomSequence = new List<string>();

            for (int i = 0; i < activeSensorData.Count; i++)
            {
                var sensor = activeSensorData[i].SensorName?.ToLower() ?? "";
                if (sensor.StartsWith("m"))
                {
                    var room = GetRoomFromMotionSensor(sensor);
                    if (!string.IsNullOrEmpty(room) && (roomSequence.Count == 0 || roomSequence[roomSequence.Count - 1] != room))
                    {
                        roomSequence.Add(room);
                    }
                }
            }

            // Back-and-forth: at least 3 room changes with pattern like A→B→A or A→B→C→B
            if (roomSequence.Count >= 3)
            {
                // Simple heuristic: if we see repeated room pairs or more than 2 transitions
                var uniqueRooms = roomSequence.Distinct().Count();
                if (uniqueRooms <= 3 && roomSequence.Count >= 4)
                {
                    ExtractedFetures.HasBackAndForthTransitions = true;
                }
            }
        }

        private void DetectPartialActivityPatterns()
        {
            var activeSensorData = LineDatas.Where(x => x.IsSensorStateOn).OrderBy(x => x.DateTimeValue).ToList();
            if (activeSensorData.Count == 0)
                return;

            // Check for abrupt start (no ramp-up motion or preparation)
            var firstSensor = activeSensorData.FirstOrDefault();
            if (firstSensor != null)
            {
                var sensorType = GetSensorType(firstSensor.SensorName?.ToLower() ?? "");
                // If first sensor is item/door/appliance but no prior motion, likely abrupt start
                if (sensorType == "Item" || sensorType == "Door" || sensorType == "Appliance")
                {
                    ExtractedFetures.StartsAbruptly = true;
                    ExtractedFetures.LikelyMissingStartPhase = true;
                    ExtractedFetures.TruncationIndicators.Add("Activity begins with object access, missing preparation phase");
                }
            }

            // Check for abrupt end (no cleanup/return phase)
            var lastSensor = activeSensorData.LastOrDefault();
            if (lastSensor != null)
            {
                var sensorType = GetSensorType(lastSensor.SensorName?.ToLower() ?? "");
                // If last sensor is item/appliance usage but no door closure or return motion
                if ((sensorType == "Item" || sensorType == "Appliance") && 
                    !ExtractedFetures.DoorSensors.Any(s => activeSensorData.Any(x => x.SensorName?.ToLower() == s && x.DateTimeValue > lastSensor.DateTimeValue)))
                {
                    ExtractedFetures.EndsAbruptly = true;
                    ExtractedFetures.LikelyMissingEndPhase = true;
                    ExtractedFetures.TruncationIndicators.Add("Activity ends without typical shutdown sensors (door closure, return to origin)");
                }
            }

            // Check for missing retrieval-return bookends
            if (ExtractedFetures.ItemSensorActivationCount > 0 && ExtractedFetures.DoorSensorActivationCount == 0)
            {
                ExtractedFetures.LikelyMissingStartPhase = true;
                ExtractedFetures.TruncationIndicators.Add("Item sensors active but no door sensors (missing retrieval phase)");
            }

            // Calculate partial activity confidence based on indicators
            ExtractedFetures.TruncationIndicatorCount = ExtractedFetures.TruncationIndicators.Count;
            if (ExtractedFetures.TruncationIndicatorCount > 0)
            {
                // Confidence increases with more indicators
                ExtractedFetures.PartialActivityConfidence = Math.Min(1.0, ExtractedFetures.TruncationIndicatorCount * 0.3);
            }
        }

        private void AnalyzeMultiPersonActivities()
        {
            if (ExtractedFetures.PersonCount <= 1)
                return;

            var activeSensorData = LineDatas.Where(x => x.IsSensorStateOn).OrderBy(x => x.DateTimeValue).ToList();
            var personMotionMap = new Dictionary<int, List<(DateTime time, string sensor, string room)>>();

            // Build person-specific motion sequences
            foreach (var data in activeSensorData)
            {
                if (!personMotionMap.ContainsKey(data.Person))
                    personMotionMap[data.Person] = new List<(DateTime, string, string)>();

                var sensor = data.SensorName?.ToLower() ?? "";
                var room = "";
                
                if (sensor.StartsWith("m"))
                {
                    room = GetRoomFromMotionSensor(sensor) ?? "";
                }

                personMotionMap[data.Person].Add((data.DateTimeValue, sensor, room));

                // Build person-to-room map
                if (!ExtractedFetures.PersonRoomMap.ContainsKey(data.Person))
                    ExtractedFetures.PersonRoomMap[data.Person] = new HashSet<string>();

                if (!string.IsNullOrEmpty(room))
                    ExtractedFetures.PersonRoomMap[data.Person].Add(room);

                // Build person-to-sensor map
                if (!ExtractedFetures.PersonToSensorMapping.ContainsKey(data.Person))
                    ExtractedFetures.PersonToSensorMapping[data.Person] = new HashSet<string>();
                
                ExtractedFetures.PersonToSensorMapping[data.Person].Add(sensor);
            }

            // Detect spatial separation between persons
            var personRooms = ExtractedFetures.PersonRoomMap.Values.ToList();
            if (personRooms.Count >= 2)
            {
                // Check if any two persons were in different rooms
                for (int i = 0; i < personRooms.Count; i++)
                {
                    for (int j = i + 1; j < personRooms.Count; j++)
                    {
                        if (!personRooms[i].Overlaps(personRooms[j]))
                        {
                            ExtractedFetures.HasSpatialSeparationBetweenPersons = true;
                            // Record which persons were in which regions
                            var persons = ExtractedFetures.PersonRoomMap.Where(kvp => kvp.Value == personRooms[i]).ToList();
                            var otherPersons = ExtractedFetures.PersonRoomMap.Where(kvp => kvp.Value == personRooms[j]).ToList();
                            ExtractedFetures.ConcurrentActivityRegions.Add(
                                $"Person(s) {string.Join(",", persons.Select(p => p.Key))}: {string.Join(",", personRooms[i])} vs " +
                                $"Person(s) {string.Join(",", otherPersons.Select(p => p.Key))}: {string.Join(",", personRooms[j])}");
                        }
                    }
                }
            }

            // Detect concurrent independent activities (different persons in different rooms at same time)
            DetectConcurrentIndependentActivities(personMotionMap);

            // Detect task interleaving and context switches
            DetectTaskInterleaving(personMotionMap);

            // Detect collaboration signals (converging patterns, handoffs)
            DetectCollaborationPatterns(personMotionMap);

            // Detect help request scenarios (pause + intervention)
            DetectHelpRequestPatterns(personMotionMap);

            ExtractedFetures.HasMultiPersonConcurrentActivities = 
                ExtractedFetures.HasSpatialSeparationBetweenPersons || 
                ExtractedFetures.ConcurrentIndependentActivityCount > 1;
        }

        private void DetectConcurrentIndependentActivities(Dictionary<int, List<(DateTime time, string sensor, string room)>> personMotionMap)
        {
            _ = 10.0; // seconds - reserved for future gap analysis (overlapping activity detection)
            var personInRoomAt = new Dictionary<int, Dictionary<string, List<DateTime>>>();

            // Build time-indexed room presence for each person
            foreach (var kvp in personMotionMap)
            {
                var person = kvp.Key;
                var motions = kvp.Value.Where(x => !string.IsNullOrEmpty(x.room)).ToList();

                if (motions.Count == 0)
                    continue;

                if (!personInRoomAt.ContainsKey(person))
                    personInRoomAt[person] = new Dictionary<string, List<DateTime>>();

                foreach (var motion in motions)
                {
                    if (!personInRoomAt[person].ContainsKey(motion.room))
                        personInRoomAt[person][motion.room] = new List<DateTime>();
                    personInRoomAt[person][motion.room].Add(motion.time);
                }
            }

            // Check for independent concurrent activities (different persons in different rooms at overlapping times)
            var persons = personInRoomAt.Keys.ToList();
            for (int i = 0; i < persons.Count; i++)
            {
                for (int j = i + 1; j < persons.Count; j++)
                {
                    var person1 = persons[i];
                    var person2 = persons[j];
                    var rooms1 = personInRoomAt[person1].Keys.ToList();
                    var rooms2 = personInRoomAt[person2].Keys.ToList();

                    // If they occupied different room sets, independent activities
                    if (!rooms1.Intersect(rooms2).Any())
                    {
                        ExtractedFetures.ConcurrentIndependentActivityCount++;
                    }
                }
            }
        }

        private void DetectTaskInterleaving(Dictionary<int, List<(DateTime time, string sensor, string room)>> personMotionMap)
        {
            foreach (var kvp in personMotionMap)
            {
                var person = kvp.Key;
                var motions = kvp.Value.Where(x => !string.IsNullOrEmpty(x.room)).ToList();

                if (motions.Count < 3)
                    continue;

                // Count room transitions and re-entries
                var roomSequence = new List<string>();
                foreach (var motion in motions)
                {
                    if (roomSequence.Count == 0 || roomSequence[roomSequence.Count - 1] != motion.room)
                        roomSequence.Add(motion.room);
                }

                // Context switches: if person revisits same room after visiting other rooms
                var uniqueRooms = roomSequence.Distinct().Count();
                var totalTransitions = roomSequence.Count;

                if (uniqueRooms >= 2 && totalTransitions > uniqueRooms + 1)
                {
                    ExtractedFetures.HasTaskInterleaving = true;
                    ExtractedFetures.ContextSwitchCount += (totalTransitions - uniqueRooms);
                }
            }
        }

        private void DetectCollaborationPatterns(Dictionary<int, List<(DateTime time, string sensor, string room)>> personMotionMap)
        {
            if (personMotionMap.Count < 2)
                return;

            var persons = personMotionMap.Keys.ToList();
            var coOccurrenceWindow = 5.0; // seconds

            for (int i = 0; i < persons.Count; i++)
            {
                for (int j = i + 1; j < persons.Count; j++)
                {
                    var person1 = persons[i];
                    var person2 = persons[j];
                    var motions1 = personMotionMap[person1].Where(x => !string.IsNullOrEmpty(x.room)).ToList();
                    var motions2 = personMotionMap[person2].Where(x => !string.IsNullOrEmpty(x.room)).ToList();

                    // Check for convergence: both in same room within time window
                    for (int m1 = 0; m1 < motions1.Count; m1++)
                    {
                        for (int m2 = 0; m2 < motions2.Count; m2++)
                        {
                            var timeDiff = Math.Abs((motions1[m1].time - motions2[m2].time).TotalSeconds);
                            if (timeDiff <= coOccurrenceWindow && motions1[m1].room == motions2[m2].room)
                            {
                                ExtractedFetures.HasCollaborationSignals = true;
                                ExtractedFetures.CollaborationIndicators.Add(
                                    $"Persons {person1} and {person2} converged in {motions1[m1].room} within {timeDiff:F1}s");
                                ExtractedFetures.MinPersonCoOccurrenceTimeGap = Math.Min(ExtractedFetures.MinPersonCoOccurrenceTimeGap, timeDiff);
                                return;
                            }
                        }
                    }

                    // Check for sequential door/item access (handoff pattern)
                    var doors1 = personMotionMap[person1].Where(x => x.sensor.StartsWith("d")).ToList();
                    var doors2 = personMotionMap[person2].Where(x => x.sensor.StartsWith("d")).ToList();

                    for (int d1 = 0; d1 < doors1.Count; d1++)
                    {
                        for (int d2 = 0; d2 < doors2.Count; d2++)
                        {
                            var timeDiff = Math.Abs((doors1[d1].time - doors2[d2].time).TotalSeconds);
                            if (timeDiff <= coOccurrenceWindow && timeDiff > 0.1) // Small delay suggests handoff
                            {
                                ExtractedFetures.PersonToPersonHandoffs.Add(
                                    $"Person {person1} accessed {doors1[d1].sensor}, then Person {person2} accessed {doors2[d2].sensor} after {timeDiff:F2}s");
                                ExtractedFetures.PersonHandoffCount++;
                            }
                        }
                    }
                }
            }
        }

        private void DetectHelpRequestPatterns(Dictionary<int, List<(DateTime time, string sensor, string room)>> personMotionMap)
        {
            if (personMotionMap.Count < 2)
                return;

            // Help request pattern: one person's activity pauses while another acts
            var persons = personMotionMap.Keys.ToList();
            var pauseThresholdSeconds = 15.0;

            for (int i = 0; i < persons.Count; i++)
            {
                var person1 = persons[i];
                var motions1 = personMotionMap[person1];

                // Calculate gaps in person1's activity
                var sortedMotions1 = motions1.OrderBy(x => x.time).ToList();
                for (int m = 1; m < sortedMotions1.Count; m++)
                {
                    var gap = (sortedMotions1[m].time - sortedMotions1[m - 1].time).TotalSeconds;
                    if (gap > pauseThresholdSeconds)
                    {
                        var pauseStart = sortedMotions1[m - 1].time;
                        var pauseEnd = sortedMotions1[m].time;

                        // Check if another person was active during this pause
                        for (int j = 0; j < persons.Count; j++)
                        {
                            if (i == j)
                                continue;

                            var person2 = persons[j];
                            var motions2 = personMotionMap[person2];
                            var activeInPauseWindow = motions2.Where(x => x.time >= pauseStart && x.time <= pauseEnd).ToList();

                            if (activeInPauseWindow.Count > 3) // Significant activity during pause
                            {
                                ExtractedFetures.HasActivityPauseForIntervention = true;
                                if (!ExtractedFetures.PausingPersons.Contains(person1))
                                    ExtractedFetures.PausingPersons.Add(person1);
                                if (!ExtractedFetures.InterveningPersons.Contains(person2))
                                    ExtractedFetures.InterveningPersons.Add(person2);
                            }
                        }
                    }
                }
            }
        }

        private string? GetSensorType(string sensorName)
        {
            if (string.IsNullOrEmpty(sensorName))
                return "Unknown";

            if (sensorName.StartsWith("m"))
                return "Motion";
            if (sensorName.StartsWith("d"))
                return "Door";
            if (sensorName.StartsWith("i"))
                return "Item";
            if (sensorName.StartsWith("ad"))
                return "Appliance";
            if (sensorName.StartsWith("l"))
                return "Light";
            if (sensorName.StartsWith("p"))
                return "Phone";
            if (sensorName.StartsWith("t"))
                return "Temperature";
            if (sensorName.StartsWith("w"))
                return "Water";

            return "Unknown";
        }

        private string? GetRoomFromMotionSensor(string sensorName)
        {
            if (string.IsNullOrEmpty(sensorName) || !sensorName.StartsWith("m"))
                return null;

            // Kitchen: M15-M23
            if ((sensorName == "m15" || sensorName == "m16" || sensorName == "m17" || 
                 sensorName == "m18" || sensorName == "m19" || sensorName == "m20" || 
                 sensorName == "m21" || sensorName == "m22" || sensorName == "m23"))
            {
                return "Kitchen";
            }
            // Living Room: M01-M14
            else if (int.TryParse(sensorName.Substring(1), out int num) && num >= 1 && num <= 14)
            {
                return "Living Room";
            }
            // Hallway: M24, M25 (M19 is boundary)
            else if (sensorName == "m24" || sensorName == "m25")
            {
                return "Hallway";
            }
            // Staircase: M26
            else if (sensorName == "m26")
            {
                return "Staircase";
            }
            // Bedroom: M27-M35
            else if (int.TryParse(sensorName.Substring(1), out num) && num >= 27 && num <= 35)
            {
                return "Bedroom";
            }
            // Bathroom: M44
            else if (sensorName == "m44")
            {
                return "Bathroom";
            }

            return null;
        }

        private void CategorizeMotionSensorRoom(string sensorName, ExtractedFetures features)
        {
            // Kitchen motion sensors: M15-M23
            if (sensorName == "m15" || sensorName == "m16" || sensorName == "m17" || 
                sensorName == "m18" || sensorName == "m19" || sensorName == "m20" || 
                sensorName == "m21" || sensorName == "m22" || sensorName == "m23")
            {
                features.RoomsInvolved.Add("Kitchen");
                features.HasKitchenActivity = true;
            }
            // Living room motion sensors: M01-M14
            else if (int.TryParse(sensorName.Substring(1), out int num) && num >= 1 && num <= 14)
            {
                features.RoomsInvolved.Add("Living Room");
                features.HasLivingRoomActivity = true;
            }
            // Hallway motion sensors: M19, M24, M25
            else if (sensorName == "m24" || sensorName == "m25")
            {
                features.RoomsInvolved.Add("Hallway");
                features.HasHallwayClosetActivity = true;
            }
            // Staircase: M26
            else if (sensorName == "m26")
            {
                features.RoomsInvolved.Add("Staircase");
            }
            // Bedroom: M27-M35
            else if (int.TryParse(sensorName.Substring(1), out num) && num >= 27 && num <= 35)
            {
                features.RoomsInvolved.Add("Bedroom");
                features.HasBedroomActivity = true;
            }
            // Bathroom: M44
            else if (sensorName == "m44")
            {
                features.RoomsInvolved.Add("Bathroom");
                features.HasBathroomActivity = true;
            }
        }

        private void CategorizeDoorSensor(string sensorName, ExtractedFetures features)
        {
            // Kitchen doors
            if (sensorName == "d12")
            {
                features.HasKitchenActivity = true;
                features.RoomsInvolved.Add("Kitchen");
            }
            // Living room (TV cabinet)
            else if (sensorName == "d05")
            {
                features.HasLivingRoomActivity = true;
                features.RoomsInvolved.Add("Living Room");
            }
            // Hallway closet
            else if (sensorName == "d11")
            {
                features.HasHallwayClosetActivity = true;
                features.HasToolActivity = true;
            }
            // Kitchen appliances
            else if (sensorName == "d08" || sensorName == "d09" || sensorName == "d10")
            {
                features.HasKitchenActivity = true;
                features.HasApplianceActivity = true;
            }
            // Cabinet doors
            else if (sensorName == "d07")
            {
                features.HasItemRetrieval = true;
                features.HasKitchenActivity = true;
            }
        }

        private void DetermineActivityPatterns()
        {
            var motionCount = ExtractedFetures.MotionSensorActivationCount;
            var duration = ExtractedFetures.ActivityDurationSeconds;

            if (duration <= 0)
                return;

            var motionFrequency = motionCount / duration;

            // High motion pattern: dense motion activations (furniture moving, multi-person activities)
            if (motionFrequency > 1.0)  // More than 1 motion per second
            {
                ExtractedFetures.HighMotionPattern = true;
            }
            // Sedentary pattern: sparse motion over extended period
            else if (motionFrequency < 0.1 && duration > 30)  // Less than 0.1 motions per second
            {
                ExtractedFetures.SedentaryPattern = true;
            }

            // Stationary activity: motion concentrated in 1-2 sensors
            if (ExtractedFetures.MotionSensors.Count <= 2 && motionCount > 5)
            {
                ExtractedFetures.IsStationaryActivity = true;
            }
        }

        private void DetermineRoomTransitions()
        {
            // Boundary sensors indicate room transitions:
            // M19: Kitchen-Hallway boundary
            // M01/M02: Living Room-Hallway entrance
            // M13: Living Room-Kitchen transition
            // M24/M25: Hallway transitions

            if (ExtractedFetures.MotionSensors.Contains("m19") || 
                ExtractedFetures.MotionSensors.Contains("m01") ||
                ExtractedFetures.MotionSensors.Contains("m02") ||
                ExtractedFetures.MotionSensors.Contains("m13") ||
                ExtractedFetures.MotionSensors.Contains("m24") ||
                ExtractedFetures.MotionSensors.Contains("m25") ||
                ExtractedFetures.MotionSensors.Contains("m26"))
            {
                ExtractedFetures.HasRoomTransitions = true;
            }
        }

        private void DetectAppliancePatterns()
        {
            // Refrigerator/Freezer (D08, D09) + M20
            if ((ExtractedFetures.DoorSensors.Contains("d08") || ExtractedFetures.DoorSensors.Contains("d09")) &&
                ExtractedFetures.MotionSensors.Contains("m20"))
            {
                ExtractedFetures.HasApplianceActivity = true;
            }

            // Microwave (D10) + M22
            if (ExtractedFetures.DoorSensors.Contains("d10") && ExtractedFetures.MotionSensors.Contains("m22"))
            {
                ExtractedFetures.HasApplianceActivity = true;
            }

            // Sink activity (AD1-B, AD1-C) + M21
            if ((ExtractedFetures.AnalogSensors.Contains("ad1-b") || ExtractedFetures.AnalogSensors.Contains("ad1-c")) &&
                ExtractedFetures.MotionSensors.Contains("m21"))
            {
                ExtractedFetures.HasWaterActivity = true;
            }

            // Stove/Burner (AD1-A) + M17
            if (ExtractedFetures.AnalogSensors.Contains("ad1-a") && ExtractedFetures.MotionSensors.Contains("m17"))
            {
                ExtractedFetures.HasApplianceActivity = true;
            }
        }

        private void DetectToolActivity()
        {
            // Tool activity indicated by:
            // - Hallway closet door (D11)
            // - Hallway motion sensors (M24, M25)
            // - Kitchen tools usage (cabinet, closet)

            if (ExtractedFetures.DoorSensors.Contains("d11") ||
                ExtractedFetures.MotionSensors.Contains("m25") ||
                (ExtractedFetures.HasHallwayClosetActivity && ExtractedFetures.MotionSensorActivationCount > 3))
            {
                ExtractedFetures.HasToolActivity = true;
            }

            // Kitchen tool activity: cabinet access + specific motion patterns
            if (ExtractedFetures.DoorSensors.Contains("d07") && 
                ExtractedFetures.MotionSensors.Count >= 2 &&
                ExtractedFetures.HasKitchenActivity)
            {
                ExtractedFetures.HasToolActivity = true;
            }
        }

        internal string SerializeActivityGroupData()
        {
            return JsonConvert.SerializeObject(this, Newtonsoft.Json.Formatting.Indented);
        }
    }

    public class ExtractedFetures
    {
        /// <summary>
        /// Sensor types detected during the activity window
        /// </summary>
        public HashSet<string> SensorTypesDetected { get; set; } = new HashSet<string>();

        /// <summary>
        /// Motion sensors activated (PIR detectors)
        /// </summary>
        public HashSet<string> MotionSensors { get; set; } = new HashSet<string>();

        /// <summary>
        /// Door/cabinet sensors activated
        /// </summary>
        public HashSet<string> DoorSensors { get; set; } = new HashSet<string>();

        /// <summary>
        /// Item use sensors activated (oatmeal, raisins, bowl, measuring spoon, medicine, pot, phone book, etc.)
        /// </summary>
        public HashSet<string> ItemSensors { get; set; } = new HashSet<string>();

        /// <summary>
        /// Analog/appliance sensors (water level, burner, temperature)
        /// </summary>
        public HashSet<string> AnalogSensors { get; set; } = new HashSet<string>();

        /// <summary>
        /// Light/electrical sensors (light switches, fixtures)
        /// </summary>
        public HashSet<string> LightSensors { get; set; } = new HashSet<string>();

        /// <summary>
        /// Rooms where activity was detected based on motion sensors
        /// </summary>
        public HashSet<string> RoomsInvolved { get; set; } = new HashSet<string>();

        /// <summary>
        /// Number of distinct sensor activations
        /// </summary>
        public int TotalSensorActivations { get; set; }

        /// <summary>
        /// Number of distinct sensors that were activated
        /// </summary>
        public int DistinctSensorsCount { get; set; }

        /// <summary>
        /// Count of motion sensor activations only
        /// </summary>
        public int MotionSensorActivationCount { get; set; }

        /// <summary>
        /// Count of door sensor activations
        /// </summary>
        public int DoorSensorActivationCount { get; set; }

        /// <summary>
        /// Count of item sensor activations
        /// </summary>
        public int ItemSensorActivationCount { get; set; }

        /// <summary>
        /// Sequence of sensor activations (useful for pattern recognition)
        /// </summary>
        public List<string> SensorActivationSequence { get; set; } = new List<string>();

        /// <summary>
        /// Kitchen-related activities detected (cabinet, refrigerator, freezer, microwave, stove, sink)
        /// </summary>
        public bool HasKitchenActivity { get; set; }

        /// <summary>
        /// Living room activities detected (couch, TV, furniture, checkers)
        /// </summary>
        public bool HasLivingRoomActivity { get; set; }

        /// <summary>
        /// Hallway/closet activities detected (tool retrieval, movement between rooms)
        /// </summary>
        public bool HasHallwayClosetActivity { get; set; }

        /// <summary>
        /// Bedroom activities detected
        /// </summary>
        public bool HasBedroomActivity { get; set; }

        /// <summary>
        /// Bathroom activities detected
        /// </summary>
        public bool HasBathroomActivity { get; set; }

        /// <summary>
        /// Movement pattern: sparse motion over time (sedentary)
        /// </summary>
        public bool SedentaryPattern { get; set; }

        /// <summary>
        /// Movement pattern: dense overlapping motion (furniture moving, multiple people)
        /// </summary>
        public bool HighMotionPattern { get; set; }

        /// <summary>
        /// Movement pattern: boundary crossings detected (room transitions)
        /// </summary>
        public bool HasRoomTransitions { get; set; }

        /// <summary>
        /// Indicates if water-related activities detected (sink, drinking, cleaning)
        /// </summary>
        public bool HasWaterActivity { get; set; }

        /// <summary>
        /// Indicates if appliance-related activities detected (microwave, refrigerator, freezer, stove)
        /// </summary>
        public bool HasApplianceActivity { get; set; }

        /// <summary>
        /// Indicates if item retrieval from cabinets/shelves detected
        /// </summary>
        public bool HasItemRetrieval { get; set; }

        /// <summary>
        /// Time duration of the activity window (in seconds)
        /// </summary>
        public double ActivityDurationSeconds { get; set; }

        /// <summary>
        /// Frequency of motion activations per minute
        /// </summary>
        public double MotionFrequencyPerMinute { get; set; }

        /// <summary>
        /// Indicates if tool-related activities detected (broom, pan, watering can)
        /// </summary>
        public bool HasToolActivity { get; set; }

        /// <summary>
        /// Indicates stationary activity pattern (centered on one area)
        /// </summary>
        public bool IsStationaryActivity { get; set; }

        /// <summary>
        /// Count of distinct persons involved in the activity
        /// </summary>
        public int PersonCount { get; set; }

        // ====== SPATIO-TEMPORAL PATTERN FEATURES ======

        /// <summary>
        /// Spatial coverage: number of distinct motion sensors activated.
        /// High coverage suggests roaming/multi-area tasks; low coverage suggests localized activity.
        /// </summary>
        public int SpatialCoverageMotionSensorCount { get; set; }

        /// <summary>
        /// Total number of rooms involved in the activity.
        /// Single-room vs multi-room activities have different semantic meanings.
        /// </summary>
        public int RoomCount { get; set; }

        /// <summary>
        /// Detected sensor co-occurrence patterns (door + motion, motion + item, etc.).
        /// Indicates meaningful object interactions rather than simple presence.
        /// </summary>
        public List<string> SensorCoOccurrencePatterns { get; set; } = new List<string>();

        /// <summary>
        /// Number of distinct sensor co-occurrence patterns detected.
        /// Higher complexity suggests multi-step task with object manipulation.
        /// </summary>
        public int CoOccurrencePatternCount { get; set; }

        /// <summary>
        /// Indicates presence of door + motion co-occurrence (cabinet/appliance interaction).
        /// Common in retrieval, preparation, and usage tasks.
        /// </summary>
        public bool HasDoorMotionCoOccurrence { get; set; }

        /// <summary>
        /// Indicates presence of door + item co-occurrence (object retrieval/return).
        /// Specific indicator of object manipulation tasks.
        /// </summary>
        public bool HasDoorItemCoOccurrence { get; set; }

        /// <summary>
        /// Indicates presence of motion + item co-occurrence (item interaction while moving).
        /// Suggests transport or assembly-like activities.
        /// </summary>
        public bool HasMotionItemCoOccurrence { get; set; }

        /// <summary>
        /// Indicates presence of motion + water/appliance co-occurrence.
        /// Specific to cooking, cleaning, or plant care tasks.
        /// </summary>
        public bool HasMotionApplianceCoOccurrence { get; set; }

        /// <summary>
        /// Multi-occupant signal: concurrent motion in different rooms within short time window.
        /// Indicates potential collaboration or task interruption scenarios.
        /// </summary>
        public bool HasConcurrentMotionInDifferentRooms { get; set; }

        /// <summary>
        /// Back-and-forth transitions: repeated movement between same rooms.
        /// Suggests searching, task coordination, or interrupted task resumption.
        /// </summary>
        public bool HasBackAndForthTransitions { get; set; }

        /// <summary>
        /// Temporal aspect: whether activity shows temporal continuity (continuous) vs gaps (interrupted).
        /// </summary>
        public bool IsTemporallyContiguous { get; set; }

        /// <summary>
        /// Maximum time gap (in seconds) between consecutive sensor activations.
        /// Helps identify naturally segmented or interrupted activities.
        /// </summary>
        public double MaximumTemporalGapSeconds { get; set; }

        /// <summary>
        /// Average time gap (in seconds) between consecutive sensor activations.
        /// Low gaps suggest coordinated activity; high gaps suggest waiting or idle periods.
        /// </summary>
        public double AverageTemporalGapSeconds { get; set; }

        /// <summary>
        /// Activation density: ratio of distinct sensors to total activations.
        /// High density means repeated use of same sensors; low density means diverse sensor use.
        /// </summary>
        public double ActivationDensityRatio { get; set; }

        /// <summary>
        /// Temporal pattern classification:
        /// - "Continuous": consistent sensor activity throughout
        /// - "Bursty": clusters of activity with gaps
        /// - "Sparse": widely separated activations
        /// </summary>
        public string TemporalPatternType { get; set; } = "Unknown";

        /// <summary>
        /// Sequence complexity: count of unique sensor-to-sensor transitions in activation sequence.
        /// Indicates structural complexity of the activity workflow.
        /// </summary>
        public int SequenceComplexity { get; set; }

        /// <summary>
        /// Start room: first room where activity began (based on motion sensors).
        /// </summary>
        public string StartRoom { get; set; } = "Unknown";

        /// <summary>
        /// End room: last room where activity ended.
        /// Useful for inferring task completion and current location.
        /// </summary>
        public string EndRoom { get; set; } = "Unknown";

        /// <summary>
        /// Indicates if activity shows retrieval-return pattern (object picked up and returned).
        /// Characteristic of tool use and item restocking tasks.
        /// </summary>
        public bool HasRetrievalReturnPattern { get; set; }

        /// <summary>
        /// Number of times same room was re-entered.
        /// High count suggests task with multiple stages or searching behavior.
        /// </summary>
        public int RoomRe_EntryCount { get; set; }

        /// <summary>
        /// Boundary crossing count: number of times boundary sensors (M19, M01, M02, M13, M24, M26) were crossed.
        /// </summary>
        public int BoundaryCrossingCount { get; set; }

        // ====== PARTIAL ACTIVITY & WINDOW TRUNCATION FEATURES ======

        /// <summary>
        /// Indicates if activity likely starts abruptly without typical initialization phase.
        /// Suggests the observation window captured the activity mid-stream.
        /// </summary>
        public bool StartsAbruptly { get; set; }

        /// <summary>
        /// Indicates if activity likely ends abruptly without typical completion/cleanup phase.
        /// Suggests the observation window ends before activity completion.
        /// </summary>
        public bool EndsAbruptly { get; set; }

        /// <summary>
        /// Confidence (0.0-1.0) that this is a partial/truncated activity observation.
        /// Higher values indicate stronger evidence of an incomplete window.
        /// </summary>
        public double PartialActivityConfidence { get; set; }

        /// <summary>
        /// Indicates if likely missing retrieval/preparation startup phase.
        /// Typical for activities that begin mid-task (e.g., already holding an object).
        /// </summary>
        public bool LikelyMissingStartPhase { get; set; }

        /// <summary>
        /// Indicates if likely missing completion/cleanup/return phase.
        /// Typical when activity ends suddenly without typical shutdown sensors.
        /// </summary>
        public bool LikelyMissingEndPhase { get; set; }

        /// <summary>
        /// List of indicators suggesting this window contains a truncated/partial activity.
        /// Examples: "No initial motion before object retrieval", "Ends without door closure"
        /// </summary>
        public List<string> TruncationIndicators { get; set; } = new List<string>();

        /// <summary>
        /// Number of truncation indicators detected (measure of confidence in partial classification).
        /// </summary>
        public int TruncationIndicatorCount { get; set; }

        // ====== MULTI-PERSON CONCURRENT ACTIVITY FEATURES ======

        /// <summary>
        /// Dictionary mapping person ID to list of rooms they occupied during the observation.
        /// Enables per-person activity tracking and spatial separation analysis.
        /// </summary>
        public Dictionary<int, HashSet<string>> PersonRoomMap { get; set; } = new Dictionary<int, HashSet<string>>();

        /// <summary>
        /// Dictionary mapping person ID to their primary sensors (motion and item sensors they activated).
        /// Useful for person-specific activity reconstruction.
        /// </summary>
        public Dictionary<int, HashSet<string>> PersonToSensorMapping { get; set; } = new Dictionary<int, HashSet<string>>();

        /// <summary>
        /// Indicates if multiple persons were active in concurrent but separate activities.
        /// Different from single-person or collaborative activities.
        /// </summary>
        public bool HasMultiPersonConcurrentActivities { get; set; }

        /// <summary>
        /// Number of persons showing independent activity patterns (different rooms/sensors).
        /// </summary>
        public int ConcurrentIndependentActivityCount { get; set; }

        /// <summary>
        /// Indicates if persons were in physically separated rooms during overlapping time periods.
        /// Suggests independent concurrent tasks.
        /// </summary>
        public bool HasSpatialSeparationBetweenPersons { get; set; }

        /// <summary>
        /// List of room pairs occupied by different persons simultaneously.
        /// Example: ["Person 1: Kitchen, Person 2: Living Room"]
        /// </summary>
        public List<string> ConcurrentActivityRegions { get; set; } = new List<string>();

        /// <summary>
        /// Indicates task interleaving: persons switching between rooms or activities in coordinated patterns.
        /// Suggests either collaboration or task interruption scenarios.
        /// </summary>
        public bool HasTaskInterleaving { get; set; }

        /// <summary>
        /// Count of task context switches detected (e.g., Person A leaves Kitchen, then returns).
        /// Higher counts suggest coordinated or interrupted activities.
        /// </summary>
        public int ContextSwitchCount { get; set; }

        /// <summary>
        /// List of collaboration indicators suggesting persons are working together.
        /// Examples: "Both in kitchen after 5s", "Converging motion patterns", "Sequential tool access"
        /// </summary>
        public List<string> CollaborationIndicators { get; set; } = new List<string>();

        /// <summary>
        /// Indicates strong signs of multi-person coordination or collaboration.
        /// Based on converging motion patterns and temporal co-occurrence in same rooms.
        /// </summary>
        public bool HasCollaborationSignals { get; set; }

        /// <summary>
        /// Minimum time window (in seconds) between different persons activating sensors in same room.
        /// Small values suggest close coordination or direct handoff.
        /// </summary>
        public double MinPersonCoOccurrenceTimeGap { get; set; } = double.MaxValue;

        /// <summary>
        /// List of door/item sensor handoffs between persons (e.g., "Person A opens cabinet, Person B accesses item").
        /// Indicator of coordination or task division.
        /// </summary>
        public List<string> PersonToPersonHandoffs { get; set; } = new List<string>();

        /// <summary>
        /// Number of detected handoff points between persons (tool passing, sequential access patterns).
        /// </summary>
        public int PersonHandoffCount { get; set; }

        /// <summary>
        /// Indicates if one person's activity appears to pause while another acts (possible help request).
        /// Relevant to tasks with explicit "request help" semantics.
        /// </summary>
        public bool HasActivityPauseForIntervention { get; set; }

        /// <summary>
        /// Person(s) who appear to have paused their activity.
        /// </summary>
        public List<int> PausingPersons { get; set; } = new List<int>();

        /// <summary>
        /// Person(s) who appear to have intervened or helped.
        /// </summary>
        public List<int> InterveningPersons { get; set; } = new List<int>();

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== EXTRACTED FEATURES ===");
            sb.AppendLine();
            
            sb.AppendLine("--- BASIC SENSOR INFORMATION ---");
            sb.AppendLine($"TriggeredSensors: {string.Join(",", SensorTypesDetected.OrderBy(x => x))}");
            sb.AppendLine($"MotionSensors: {string.Join(",", MotionSensors.OrderBy(x => x))}");
            sb.AppendLine($"DoorSensors: {string.Join(",", DoorSensors.OrderBy(x => x))}");
            sb.AppendLine($"ItemSensors: {string.Join(",", ItemSensors.OrderBy(x => x))}");
            sb.AppendLine($"AnalogSensors: {string.Join(",", AnalogSensors.OrderBy(x => x))}");
            sb.AppendLine($"LightSensors: {string.Join(",", LightSensors.OrderBy(x => x))}");
            sb.AppendLine($"TotalActivations: {TotalSensorActivations}");
            sb.AppendLine($"DistinctSensors: {DistinctSensorsCount}");
            sb.AppendLine($"MotionActivations: {MotionSensorActivationCount}");
            sb.AppendLine($"DoorActivations: {DoorSensorActivationCount}");
            sb.AppendLine($"ItemActivations: {ItemSensorActivationCount}");
            sb.AppendLine();

            sb.AppendLine("--- TEMPORAL DURATION & FREQUENCY ---");
            sb.AppendLine($"Activity Duration: {ActivityDurationSeconds:F2} seconds");
            sb.AppendLine($"Motion Frequency: {MotionFrequencyPerMinute:F2} per minute");
            sb.AppendLine($"Average Temporal Gap: {AverageTemporalGapSeconds:F3} seconds");
            sb.AppendLine($"Maximum Temporal Gap: {MaximumTemporalGapSeconds:F3} seconds");
            sb.AppendLine($"Temporal Pattern Type: {TemporalPatternType}");
            sb.AppendLine($"Temporally Contiguous: {IsTemporallyContiguous}");
            sb.AppendLine();

            sb.AppendLine("--- SPATIAL LOCATION & COVERAGE ---");
            sb.AppendLine($"Rooms Involved: {string.Join(", ", RoomsInvolved.OrderBy(x => x))}");
            sb.AppendLine($"Room Count: {RoomCount}");
            sb.AppendLine($"Start Room: {StartRoom}");
            sb.AppendLine($"End Room: {EndRoom}");
            sb.AppendLine($"Spatial Coverage (Motion Sensors): {SpatialCoverageMotionSensorCount}");
            sb.AppendLine($"Room Re-Entry Count: {RoomRe_EntryCount}");
            sb.AppendLine($"Boundary Crossing Count: {BoundaryCrossingCount}");
            sb.AppendLine();

            sb.AppendLine("--- ROOM TRANSITIONS & MOVEMENT ---");
            sb.AppendLine($"Room Transitions Detected: {HasRoomTransitions}");
            sb.AppendLine($"Back-and-Forth Transitions: {HasBackAndForthTransitions}");
            sb.AppendLine($"Concurrent Motion in Different Rooms: {HasConcurrentMotionInDifferentRooms}");
            sb.AppendLine();

            sb.AppendLine("--- MOTION PATTERNS ---");
            sb.AppendLine($"Sedentary Pattern: {SedentaryPattern}");
            sb.AppendLine($"High Motion Pattern: {HighMotionPattern}");
            sb.AppendLine($"Stationary Activity: {IsStationaryActivity}");
            sb.AppendLine($"Activation Density Ratio: {ActivationDensityRatio:F3}");
            sb.AppendLine();

            sb.AppendLine("--- SENSOR CO-OCCURRENCE & OBJECT INTERACTION ---");
            sb.AppendLine($"Sensor Co-occurrence Patterns: {string.Join(", ", SensorCoOccurrencePatterns)}");
            sb.AppendLine($"Co-occurrence Pattern Count: {CoOccurrencePatternCount}");
            sb.AppendLine($"Door-Motion Co-occurrence: {HasDoorMotionCoOccurrence}");
            sb.AppendLine($"Door-Item Co-occurrence: {HasDoorItemCoOccurrence}");
            sb.AppendLine($"Motion-Item Co-occurrence: {HasMotionItemCoOccurrence}");
            sb.AppendLine($"Motion-Appliance Co-occurrence: {HasMotionApplianceCoOccurrence}");
            sb.AppendLine($"Retrieval-Return Pattern: {HasRetrievalReturnPattern}");
            sb.AppendLine();

            sb.AppendLine("--- ACTIVITY SEMANTICS ---");
            sb.AppendLine($"Kitchen Activity: {HasKitchenActivity}");
            sb.AppendLine($"Living Room Activity: {HasLivingRoomActivity}");
            sb.AppendLine($"Hallway/Closet Activity: {HasHallwayClosetActivity}");
            sb.AppendLine($"Bedroom Activity: {HasBedroomActivity}");
            sb.AppendLine($"Bathroom Activity: {HasBathroomActivity}");
            sb.AppendLine($"Water Activity: {HasWaterActivity}");
            sb.AppendLine($"Appliance Activity: {HasApplianceActivity}");
            sb.AppendLine($"Item Retrieval: {HasItemRetrieval}");
            sb.AppendLine($"Tool Activity: {HasToolActivity}");
            sb.AppendLine();

            sb.AppendLine("--- SEQUENCE & COMPLEXITY ---");
            sb.AppendLine($"Sequence Complexity: {SequenceComplexity}");
            sb.AppendLine($"Sensor Activation Sequence: {string.Join("->", SensorActivationSequence)}");
            sb.AppendLine($"Persons Involved: {PersonCount}");
            sb.AppendLine();

            sb.AppendLine("--- PARTIAL ACTIVITY & WINDOW TRUNCATION ---");
            sb.AppendLine($"Starts Abruptly: {StartsAbruptly}");
            sb.AppendLine($"Ends Abruptly: {EndsAbruptly}");
            sb.AppendLine($"Partial Activity Confidence: {PartialActivityConfidence:F2}");
            sb.AppendLine($"Likely Missing Start Phase: {LikelyMissingStartPhase}");
            sb.AppendLine($"Likely Missing End Phase: {LikelyMissingEndPhase}");
            sb.AppendLine($"Truncation Indicator Count: {TruncationIndicatorCount}");
            sb.AppendLine($"Truncation Indicators: {string.Join("; ", TruncationIndicators)}");
            sb.AppendLine();

            sb.AppendLine("--- MULTI-PERSON CONCURRENT ACTIVITIES ---");
            sb.AppendLine($"Multi-Person Concurrent Activities: {HasMultiPersonConcurrentActivities}");
            sb.AppendLine($"Concurrent Independent Activity Count: {ConcurrentIndependentActivityCount}");
            sb.AppendLine($"Spatial Separation Between Persons: {HasSpatialSeparationBetweenPersons}");
            sb.AppendLine($"Task Interleaving: {HasTaskInterleaving}");
            sb.AppendLine($"Context Switch Count: {ContextSwitchCount}");
            sb.AppendLine($"Has Collaboration Signals: {HasCollaborationSignals}");
            sb.AppendLine($"Min Person Co-Occurrence Gap: {(MinPersonCoOccurrenceTimeGap == double.MaxValue ? "N/A" : MinPersonCoOccurrenceTimeGap.ToString("F3"))} seconds");
            sb.AppendLine($"Person Handoff Count: {PersonHandoffCount}");
            sb.AppendLine($"Has Activity Pause for Intervention: {HasActivityPauseForIntervention}");
            if (PausingPersons.Count > 0)
                sb.AppendLine($"Pausing Persons: {string.Join(", ", PausingPersons)}");
            if (InterveningPersons.Count > 0)
                sb.AppendLine($"Intervening Persons: {string.Join(", ", InterveningPersons)}");
            sb.AppendLine();

            sb.AppendLine("--- PERSON-SPECIFIC ACTIVITY MAPS ---");
            foreach (var kvp in PersonRoomMap)
            {
                sb.AppendLine($"Person {kvp.Key} Rooms: {string.Join(", ", kvp.Value.OrderBy(x => x))}");
            }
            foreach (var kvp in PersonToSensorMapping)
            {
                sb.AppendLine($"Person {kvp.Key} Sensors: {string.Join(", ", kvp.Value.OrderBy(x => x))}");
            }
            if (ConcurrentActivityRegions.Count > 0)
                sb.AppendLine($"Concurrent Activity Regions: {string.Join("; ", ConcurrentActivityRegions)}");
            if (CollaborationIndicators.Count > 0)
                sb.AppendLine($"Collaboration Indicators: {string.Join("; ", CollaborationIndicators)}");
            if (PersonToPersonHandoffs.Count > 0)
                sb.AppendLine($"Person-to-Person Handoffs: {string.Join("; ", PersonToPersonHandoffs)}");
            sb.AppendLine();

            return sb.ToString();
        }
    }
}


