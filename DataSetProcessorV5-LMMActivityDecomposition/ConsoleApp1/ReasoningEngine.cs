using LLama;
using LLama.Common;
using LLama.Sampling;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ConsoleApp1
{
    public class ReasoningEngine
    {
        private static readonly Lazy<ReasoningEngine> _instance = new Lazy<ReasoningEngine>(() => new ReasoningEngine());
        private LLamaWeights? _model;
        private LLamaContext? _context;
        private InteractiveExecutor? _executor;

        public static ReasoningEngine Instance => _instance.Value;

        private ReasoningEngine() { }

        public void LoadModel(string modelPath, uint contextSize = 2048, int gpuLayers = 0)
        {
            if (!File.Exists(modelPath))
            {
                throw new FileNotFoundException($"Model file not found at {modelPath}. Please download a GGUF model (e.g., Phi-4-GGUF or Llama-3.2-3B-Instruct-GGUF with Q4_K_M quantization) and place it in the specified path.", modelPath);
            }

            var parameters = new ModelParams(modelPath)
            {
                ContextSize = contextSize,
                GpuLayerCount = gpuLayers
            };
            _model = LLamaWeights.LoadFromFile(parameters);
            _context = _model.CreateContext(parameters);
            _executor = new InteractiveExecutor(_context);
        }

        public async Task<ActivityPrediction> GetActivityReasoning(PromptConstruction prompt)
        {
            if (_model == null || _context == null || _executor == null)
            {
                throw new InvalidOperationException("Model is not loaded. Please call LoadModel() first.");
            }

            var inferenceParams = new InferenceParams()
            {
                AntiPrompts = new List<string> { "<|eot_id|>" },
                SamplingPipeline = new DefaultSamplingPipeline
                {
                    Temperature = 0.8f,
                    TopP = 0.5f,
                    MinP = 0.05f,
                    RepeatPenalty = 1.10f,     // try 1.10–1.20
                }
            };

            var fullResponse = new StringBuilder();
            var previousColor = Console.ForegroundColor;
            try
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write("LLM Response: ");
                await foreach (var text in _executor.InferAsync(prompt.FullPrompt, inferenceParams))
                {
                    fullResponse.Append(text);
                    Console.Write(text);
                }                
                //await foreach (var text in _executor.InferAsync(prompt.FullPrompt, inferenceParams))
                //{
                //    fullResponse.Append(text);
                //}
                Console.WriteLine();
            }
            finally
            {
                Console.ForegroundColor = previousColor;
            }
            var result = ParseResponse(fullResponse.ToString());            
            return result;
        }

        private ActivityPrediction ParseResponse(string llmResponse)
        {
            try
            {
                // The LLM is instructed to return JSON. Extract JSON from response.
                // Handles both plain JSON and markdown-wrapped JSON (```json ... ```)
                var jsonMatch = Regex.Match(llmResponse, @"({[\s\S]*?})\s*(?:```|$)", RegexOptions.IgnoreCase);
                if (jsonMatch.Success)
                {
                    var json = jsonMatch.Groups[1].Value;
                    var parsed = JsonDocument.Parse(json);
                    var root = parsed.RootElement;

                    // Extract Activity1, Activity2, Confidence1, Confidence2
                    int? activity1 = null;
                    int? activity2 = null;
                    int confidence1 = 0;
                    int confidence2 = 0;

                    if (root.TryGetProperty("ActivityId1", out var activity1Element) && activity1Element.ValueKind != JsonValueKind.Null)
                    {
                        activity1 = activity1Element.GetInt32();
                    }

                    if (root.TryGetProperty("ActivityId2", out var activity2Element) && activity2Element.ValueKind != JsonValueKind.Null)
                    {
                        activity2 = activity2Element.GetInt32();
                    }

                    if (root.TryGetProperty("Confidence1", out var confidence1Element))
                    {
                        confidence1 = confidence1Element.GetInt32();
                    }

                    if (root.TryGetProperty("Confidence2", out var confidence2Element))
                    {
                        confidence2 = confidence2Element.GetInt32();
                    }

                    return new ActivityPrediction
                    {
                        ActivityId1 = activity1,
                        ActivityId2 = activity2,
                        Confidence1 = confidence1,
                        Confidence2 = confidence2
                    };
                }
            }
            catch (JsonException ex)
            {
                // Fallback if JSON is malformed
                Console.WriteLine($"JSON parsing error: {ex.Message}");
                return new ActivityPrediction { ActivityId1 = null, ActivityId2 = null, Confidence1 = 0, Confidence2 = 0 };
            }

            // Fallback if no JSON is found
            Console.WriteLine($"No JSON found in LLM response");
            return new ActivityPrediction { ActivityId1 = null, ActivityId2 = null, Confidence1 = 0, Confidence2 = 0, FullResponse = llmResponse };
        }

        public static void ShutDown()
        {
            if (_instance.IsValueCreated)
            {
                _instance.Value._model?.Dispose();
                _instance.Value._context?.Dispose();
            }
        }
    }
}
