using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ConsoleApp1
{
    public class PromptConstruction
    {
        public string FullPrompt { get; private set; }

        // Activity definitions mapped to IDs (1-15)
        private static readonly Dictionary<int, string> ActivityDefinitions = new()
        {
            { 1, "Fill medication dispenser in the kitchen using items from cabinet, return items when done" },
            { 2, "Hang up clothes in hallway closet, clothes laid out on living room couch" },
            { 3, "Move couch and coffee table to other side of living room" },
            { 4, "Sit on couch and read a magazine" },
            { 5, "Water plants around apartment using watering can from hallway closet, return when done" },
            { 6, "Sweep kitchen floor with broom and dust pan from kitchen closet, return tools when done" },
            { 7, "Play checkers game (max 5 minutes)" },
            { 8, "Set out ingredients for dinner in kitchen" },
            { 9, "Set dining room table for dinner" },
            { 10, "Read magazine on living room couch" },
            { 11, "Simulate paying electric bill: retrieve check/pen/envelope from TV cabinet, use phone book in dining room" },
            { 12, "Gather food for picnic from kitchen cupboard and pack in picnic basket" },
            { 13, "Retrieve dishes from kitchen cabinet" },
            { 14, "Pack supplies in picnic basket" },
            { 15, "Pack food in picnic basket and bring to front door" }
        };

        // Static initialization prompt - computed once
        private static readonly Lazy<string> StaticPromptInit = new(() => GenerateStaticPrompt());

        public PromptConstruction()
        {
            FullPrompt = string.Empty;
            // The prompt is constructed in the Populate method
        }

        public void Populate(ActivityGroup activityGroup)
        {
            if (activityGroup?.ExtractedFetures == null)
                return;

            var features = activityGroup.ExtractedFetures;
            var report = GenerateFeatureReport(features);

            FullPrompt = $"{StaticPromptInit.Value}\n Sensor data report \n{report}";
        }

        private static string GenerateStaticPrompt()
        {
            var sb = new StringBuilder();
            sb.AppendLine("You are a machine that only returns a single JSON object based on a sensor data report." +
                " Strict requirmeents: Return ONLY a single valid JSON object. No explanations, no markdown, no extra text." +
                "The JSON object must have exactly four fields, consisting the most relevant activitites found: 'ActivityId1': <int 1-15 or null> , 'ActivityId2': <int 1-15 or null> , 'Confidence1': <0-100>,'Confidence2': <0-100>");           
              
            sb.AppendLine("ACTIVITY DEFINITIONS:");
            sb.AppendLine("Id = 1: Fill medication dispenser in kitchen (cabinet→dispenser→return) - Person A");
            sb.AppendLine("Id = 2: Hang up clothes in hallway closet (retrieve from living room couch) - Person B");
            sb.AppendLine("Id = 3: Move couch & coffee table to other side of living room - Person B (may request Person A help)");
            sb.AppendLine("Id =4: Sit on couch & read magazine - Person B");
            sb.AppendLine("Id =5: Water plants using watering can from hallway closet - Person A");
            sb.AppendLine("Id =6: Sweep kitchen floor (broom/dustpan from kitchen closet, return) - Person B");
            sb.AppendLine("Id =7: Play checkers game (max 5 min) - Persons A & B");
            sb.AppendLine("Id =8: Set out dinner ingredients in kitchen - Person A");
            sb.AppendLine("Id =9: Set dining room table for dinner - Person B");
            sb.AppendLine("Id =10: Read magazine on living room couch - Person A");
            sb.AppendLine("Id =11 :Simulate pay bill (check/pen/envelope from TV cabinet, phone book in dining room) - Person B (may request Person A help)");
            sb.AppendLine("Id =12: Gather food for picnic from kitchen cupboard & pack in basket - Person A");
            sb.AppendLine("Id =13: Retrieve dishes from kitchen cabinet - Person B (may request Person A help)");
            sb.AppendLine("Id =14: Pack supplies in picnic basket - Person B");
            sb.AppendLine("Id =15: Pack food in basket & bring to front door - Person A");
            sb.AppendLine();
            
            sb.AppendLine("APARTMENT SENSOR MAP");
            sb.AppendLine("KITCHEN: M15-M23(motion), D08-D10,D12(doors), AD1-A,B,C(water/burner), I01-I07(items)");
            sb.AppendLine("LIVING ROOM: M01-M14(motion), D05(TV cabinet), I03,I05(items), couch/table areas");
            sb.AppendLine("HALLWAY: M19,M24,M25(motion), D01(entrance), D11(closet), D17(side room)");
            sb.AppendLine("HALLWAY CLOSET: D11(door) - tools/watering can stored here");
            sb.AppendLine("BEDROOM: M27-M35(motion), D03,D06(doors)");
            sb.AppendLine("BATHROOM: M44(motion), D04(door), L-11-15(fixtures)");
            sb.AppendLine("DINING ROOM: P01(phone), I08(phone book) for bill-paying task");
            sb.AppendLine("STAIRCASE: M26(motion for vertical movement)");
        

            //sb.AppendLine("KEY SENSOR PATTERNS FOR ACTIVITY RECOGNITION:");
            //sb.AppendLine("- Retrieval tasks (1,2,5,6,12,13,14,15): door→item→motion→return→door pattern");
            //sb.AppendLine("- Sedentary tasks (4,7,10,11): concentrated motion(1-4 sensors), low frequency, long duration");
            //sb.AppendLine("- Kitchen tasks (1,6,8,12): kitchen motion(M15-23) + door/cabinet + items");
            //sb.AppendLine("- Furniture moving (3): very high overlapping motion across M01-M14");
            //sb.AppendLine("- Multi-person tasks (7): overlapping motion in same room");
            //sb.AppendLine("- Room transitions: boundary sensors (M19,M25,M01-02) indicate movement between areas");
            //sb.AppendLine("- Help requests: one person pauses→other person stops current task→collaborates→resumes");
            //sb.AppendLine();

            //sb.AppendLine("JSON Response Format (REQUIRED - RETURN ONLY THE JSON, NO OTHER TEXT):");
            //sb.AppendLine("{\"Activity1\": <int 1-15 or null>, \"Activity2\": <int 1-15 or null>, \"Confidence1\": <0-100>, \"Confidence2\": <0-100>}");
            //sb.AppendLine();

            //sb.AppendLine("RECOGNITION RULES:");
            //sb.AppendLine("- Spatial separation (different rooms) → concurrent independent activities");
            //sb.AppendLine("- Overlapping motion in same room → collaboration or furniture moving");
            //sb.AppendLine("- Door+Item+Motion sequence → retrieval/return task");
            //sb.AppendLine("- Sparse motion in 1-2 sensors → sedentary activity (reading/game)");
            //sb.AppendLine("- Kitchen area motion → cooking/meal prep/cleanup tasks");
            //sb.AppendLine("- TV cabinet access → bill paying task (Activity 11)");
            //sb.AppendLine("- Partial activity → infer most likely ongoing based on sensor pattern");
            //sb.AppendLine("- Task interleaving → help request pattern detected");

            //sb.AppendLine("SENSOR DATA ANALYSIS REPORT:");           
            //sb.AppendLine("Rules:");
            //sb.AppendLine("- Spatial separation → independent concurrent activities");
            //sb.AppendLine("- Task interleaving → sequence or collaboration");
            //sb.AppendLine("- Appliance/water/items → task-specific activity");
            //sb.AppendLine("- Partial activity → infer most likely ongoing");
            //sb.AppendLine("- Stationary (4,7,10): low motion in 1-2 sensors");
            //sb.AppendLine("- Retrieval (1,2,5,6,12,13,14,15): motion→door→item→return→door");
            //sb.AppendLine("- Cooking (8,9,11): kitchen + door/appliance co-occurrence");
            //sb.AppendLine("- Furniture move (3): very high motion density");
            //sb.AppendLine();
            //sb.AppendLine("DATA:");

            //var sb = new StringBuilder();
            //sb.AppendLine("You are an AI system specialized in recognizing activities in smart environments based on sensor data patterns.");
            //sb.AppendLine();
            //sb.AppendLine("ACTIVITY DEFINITIONS:");

            //var activities = new StringBuilder();
            //foreach (var kvp in ActivityDefinitions)
            //{
            //    activities.AppendLine($"{kvp.Key,2}. {kvp.Value}");
            //}
            //sb.Append(activities.ToString());


            //var activities = new StringBuilder();
            //foreach (var kvp in ActivityDefinitions)
            //{
            //    activities.AppendLine($"{kvp.Key,2}. {kvp.Value}");
            //}
            //sb.Append(activities.ToString());
            sb.AppendLine();
            
            return sb.ToString();
        }

        //private static string GenerateStaticPromptLite()
        //{
        //    var sb = new StringBuilder();
        //    sb.AppendLine("Recognize activities (1-15) from smart apartment sensors:");
        //    sb.AppendLine();
            
        //    sb.AppendLine("TASKS: 1.Meds(A) 2.Clothes(B) 3.MoveFurn(B) 4.Read(B) 5.Water(A) 6.Sweep(B) 7.Checkers(A,B)");
        //    sb.AppendLine("8.Prep(A) 9.SetTable(B) 10.Read(A) 11.Bill(B) 12.Picnic(A) 13.Dishes(B) 14.Pack(B) 15.Deliver(A)");
        //    sb.AppendLine();
            
        //    sb.AppendLine("SENSORS: Kitchen(M15-23,D8-10,D12,AD1) Living(M1-14,D5,I3,I5) Hall(M19,M24,M25,D1,D11) Bed(M27-35,D3,D6)");
        //    sb.AppendLine();
            
        //    sb.AppendLine("PATTERNS:");
        //    sb.AppendLine("*Retrieval(1,2,5,6,12,13,14,15): door→item→motion");
        //    sb.AppendLine("*Sedentary(4,7,10,11): 1-4 sensors, low freq");
        //    sb.AppendLine("*Kitchen(1,6,8,12): M15-23 + door + items");
        //    sb.AppendLine("*Furniture(3): HIGH overlapping motion");
        //    sb.AppendLine("*Multi(7): overlapping motion same room");
        //    sb.AppendLine("*Help: one pauses→other helps→resume");
        //    sb.AppendLine();
            
        //    sb.AppendLine("JSON ONLY: {\"Activity1\": <1-15|null>, \"Activity2\": <1-15|null>, \"Confidence1\": <0-100>, \"Confidence2\": <0-100>}");
        //    sb.AppendLine();
            
        //    return sb.ToString();
        //}

        private string GenerateFeatureReport(ExtractedFetures features)
        {
            var sb = new StringBuilder();

            // Activity window
            sb.AppendLine($"Duration: {features.ActivityDurationSeconds:F1}s | Persons: {features.PersonCount} | Pattern: {features.TemporalPatternType} ({features.AverageTemporalGapSeconds:F2}s avg gap)");
            sb.AppendLine();

            // Rooms & movement
            var rooms = features.RoomsInvolved.Count > 0 ? string.Join(", ", features.RoomsInvolved) : "Unknown";
            var coverage = features.SpatialCoverageMotionSensorCount <= 2 ? "Localized" : features.SpatialCoverageMotionSensorCount <= 4 ? "Multi-area" : "Extensive";
            var motion = features.HighMotionPattern ? "HIGH" : features.SedentaryPattern ? "LOW" : "MODERATE";
            sb.AppendLine($"Rooms: {rooms} | Motion Sensors: {features.SpatialCoverageMotionSensorCount} ({coverage}) | Frequency: {features.MotionFrequencyPerMinute:F2}/min ({motion})");
            sb.AppendLine($"Transitions: {(features.HasRoomTransitions ? "Yes" : "No")} | Boundaries: {features.BoundaryCrossingCount} | Back-and-forth: {(features.HasBackAndForthTransitions ? "Yes" : "No")}");
            if (!string.IsNullOrEmpty(features.StartRoom) && features.StartRoom != "Unknown")
                sb.AppendLine($"Path: {features.StartRoom} → {features.EndRoom}");
            sb.AppendLine();

            // Sensor activity summary
            sb.AppendLine($"Sensors - Total Activations: {features.TotalSensorActivations} | Distinct Sensors: {features.DistinctSensorsCount}");

            // Activated sensors list (use activation sequence if available, else combine known sensor sets)
            if (features.SensorActivationSequence != null && features.SensorActivationSequence.Count > 0)
            {
                var activatedDistinct = features.SensorActivationSequence.Distinct().ToList();
                sb.AppendLine($"Activated Sensors ({activatedDistinct.Count}): {string.Join(", ", activatedDistinct)}");
            }
            else
            {
                var combined = new List<string>();
                if (features.MotionSensors != null) combined.AddRange(features.MotionSensors);
                if (features.DoorSensors != null) combined.AddRange(features.DoorSensors);
                if (features.ItemSensors != null) combined.AddRange(features.ItemSensors);
                if (features.AnalogSensors != null) combined.AddRange(features.AnalogSensors);
                if (features.LightSensors != null) combined.AddRange(features.LightSensors);

                var activatedDistinct = combined.Distinct().ToList();
                if (activatedDistinct.Count > 0)
                    sb.AppendLine($"Activated Sensors ({activatedDistinct.Count}): {string.Join(", ", activatedDistinct)}");
            }

            if (features.SensorTypesDetected != null && features.SensorTypesDetected.Count > 0)
                sb.AppendLine($"Sensor Types Detected: {string.Join(", ", features.SensorTypesDetected)}");

            if (features.MotionSensors != null && features.MotionSensors.Count > 0)
            {
                var topMotion = string.Join(", ", features.MotionSensors.Take(5));
                sb.AppendLine($"Motion Sensors (sample/top): {topMotion} | Count: {features.MotionSensors.Count}");
            }

            if (features.DoorSensors != null && features.DoorSensors.Count > 0)
                sb.AppendLine($"Door/Cabinet Sensors: {string.Join(", ", features.DoorSensors)}");

            if (features.ItemSensors != null && features.ItemSensors.Count > 0)
                sb.AppendLine($"Item Sensors: {string.Join(", ", features.ItemSensors)}");

            if (features.AnalogSensors != null && features.AnalogSensors.Count > 0)
                sb.AppendLine($"Analog/Appliance Sensors: {string.Join(", ", features.AnalogSensors)}");

            if (features.LightSensors != null && features.LightSensors.Count > 0)
                sb.AppendLine($"Light/Electrical Sensors: {string.Join(", ", features.LightSensors)}");

            // Activation sequence sample
            if (features.SensorActivationSequence != null && features.SensorActivationSequence.Count > 0)
            {
                var sample = string.Join(" -> ", features.SensorActivationSequence.Take(10));
                sb.AppendLine($"Activation Sequence (first 10): {sample}");
            }

            sb.AppendLine($"Density: {features.ActivationDensityRatio:F2} | Complexity: {features.SequenceComplexity} transitions");
            sb.AppendLine();

            // Object interactions
            var interactions = new List<string>();
            if (features.HasDoorMotionCoOccurrence) interactions.Add("Door-Motion");
            if (features.HasDoorItemCoOccurrence) interactions.Add("Door-Item");
            if (features.HasMotionItemCoOccurrence) interactions.Add("Motion-Item");
            if (features.HasMotionApplianceCoOccurrence) interactions.Add("Motion-Appliance");
            if (features.HasRetrievalReturnPattern) interactions.Add("Retrieval-Return");
            if (interactions.Count > 0)
                sb.AppendLine($"Co-occurrences: {string.Join(" | ", interactions)}");
            sb.AppendLine();

            // Activity context
            var contexts = new List<string>();
            if (features.HasKitchenActivity) contexts.Add("Kitchen");
            if (features.HasLivingRoomActivity) contexts.Add("Living Room");
            if (features.HasHallwayClosetActivity) contexts.Add("Hallway/Closet");
            if (features.HasApplianceActivity) contexts.Add("Appliance");
            if (features.HasWaterActivity) contexts.Add("Water");
            if (features.HasItemRetrieval) contexts.Add("Items");
            if (features.HasToolActivity) contexts.Add("Tools");
            if (contexts.Count > 0)
                sb.AppendLine($"Context: {string.Join(" | ", contexts)}");
            sb.AppendLine();

            // Movement patterns
            var patterns = new List<string>();
            if (features.SedentaryPattern) patterns.Add("SEDENTARY(sitting/stationary)");
            if (features.HighMotionPattern) patterns.Add("HIGH MOTION(furniture/multi-person)");
            if (features.IsStationaryActivity) patterns.Add("STATIONARY(1-2 sensors)");
            if (patterns.Count > 0)
                sb.AppendLine($"Patterns: {string.Join(" | ", patterns)}");
            
            sb.AppendLine();
            sb.AppendLine("Activity-Specific Feature Flags:");
            sb.AppendLine($"  - Act1_FillMedication: {features.MotionSensors.Contains("M16") && features.DoorSensors.Contains("D07") && features.ItemSensors.Contains("I06")}");
            sb.AppendLine($"  - Act2_HangClothes: {features.MotionSensors.Contains("M04") && features.MotionSensors.Contains("M25") && features.DoorSensors.Contains("D11")}");
            sb.AppendLine($"  - Act3_MoveFurniture: {features.HighMotionPattern && features.RoomsInvolved.Contains("Living Room") && features.PersonCount > 1}");
            sb.AppendLine($"  - Act4_ReadMagazineCouch: {features.SedentaryPattern && features.MotionSensors.Contains("M04")}");
            sb.AppendLine($"  - Act5_WaterPlants: {features.DoorSensors.Contains("D11") && features.HasWaterActivity && features.HasRoomTransitions}");
            sb.AppendLine($"  - Act6_SweepKitchen: {features.RoomsInvolved.Contains("Kitchen") && features.MotionSensors.Count > 3 && features.DoorSensors.Contains("D12")}");
            sb.AppendLine($"  - Act7_PlayCheckers: {features.SedentaryPattern && features.MotionSensors.Contains("M05") && features.PersonCount > 1}");
            sb.AppendLine($"  - Act8_SetOutIngredients: {features.HasKitchenActivity && features.DoorSensors.Contains("D09") && features.DoorSensors.Contains("D07")}");
            sb.AppendLine($"  - Act9_SetDiningTable: {features.MotionSensors.Contains("M18") && features.MotionSensors.Contains("M16")}");
            sb.AppendLine($"  - Act10_ReadMagazineCouch: {features.SedentaryPattern && features.MotionSensors.Contains("M04")}");
            sb.AppendLine($"  - Act11_PayBill: {features.DoorSensors.Contains("D05") && features.AnalogSensors.Contains("P01") && features.ItemSensors.Contains("I08")}");
            sb.AppendLine($"  - Act12_GatherPicnicFood: {features.HasKitchenActivity && features.DoorSensors.Contains("D07") && features.ItemSensors.Any(s => s.StartsWith("I0"))}");
            sb.AppendLine($"  - Act13_RetrieveDishes: {features.HasKitchenActivity && features.DoorSensors.Contains("D07")}");
            sb.AppendLine($"  - Act14_PackPicnicSupplies: {features.HasKitchenActivity || features.HasLivingRoomActivity}");
            sb.AppendLine($"  - Act15_PackAndMoveBasket: {features.HasKitchenActivity && features.MotionSensors.Contains("M24") && features.DoorSensors.Contains("D01")}");
            sb.AppendLine();

            // Partial activity
            if (features.PartialActivityConfidence > 0)
            {
                sb.AppendLine($"⚠ Partial Activity ({features.PartialActivityConfidence:P0}): {(features.StartsAbruptly ? "abrupt-start " : "")}{(features.EndsAbruptly ? "abrupt-end" : "")} ");
            }            

            return sb.ToString();
        }
    }
}
