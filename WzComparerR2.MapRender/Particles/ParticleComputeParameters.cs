using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace WzComparerR2.MapRender.Particles
{
    internal sealed class ParticleComputeParameters
    {
        internal const int Resolution = 1024;
        // These orders are the compiled cm[] ABI, not the WZ property's insertion order.
        private static readonly Dictionary<string, ParameterData[]> ModuleParameters =
            new Dictionary<string, ParameterData[]>
        {
            {
                "shape_rectangle_easy", new[]
                {
                    new ParameterData("rect", 4),
                    new ParameterData("thickness", 1),
                    new ParameterData("direction", 2),
                    new ParameterData("rotation", 1),
                    new ParameterData("randomize_direction", 1),
                    new ParameterData("randomize_position", 1)
                }
            },
            {
                "shape_rectangle", new[]
                {
                    new ParameterData("rect", 4),
                    new ParameterData("thickness", 1),
                    new ParameterData("direction", 2),
                    new ParameterData("speed", 1),
                    new ParameterData("rotation", 1),
                    new ParameterData("randomize_direction", 1),
                    new ParameterData("randomize_position", 1)
                }
            },
            {
                "shape_circle_easy", new[]
                {
                    new ParameterData("radius", 1),
                    new ParameterData("radius_thickness", 1),
                    new ParameterData("start_angle", 1),
                    new ParameterData("rotation", 1),
                    new ParameterData("arc", 1),
                    new ParameterData("mode", 1),
                    new ParameterData("spread", 1),
                    new ParameterData("loop_speed", 1),
                    new ParameterData("randomize_direction", 1),
                    new ParameterData("spherize_direction", 1),
                    new ParameterData("randomize_position", 1),
                    new ParameterData("scale", 2)
                }
            },
            {
                "shape_circle", new[]
                {
                    new ParameterData("radius", 1),
                    new ParameterData("radius_thickness", 1),
                    new ParameterData("start_angle", 1),
                    new ParameterData("rotation", 1),
                    new ParameterData("arc", 1),
                    new ParameterData("speed", 1),
                    new ParameterData("mode", 1),
                    new ParameterData("spread", 1),
                    new ParameterData("loop_speed", 1),
                    new ParameterData("randomize_direction", 1),
                    new ParameterData("spherize_direction", 1),
                    new ParameterData("randomize_position", 1),
                    new ParameterData("scale", 2)
                }
            },
            {
                "force_over_noise", new[]
                {
                    new ParameterData("fieldsize", 2),
                    new ParameterData("strength", 1),
                    new ParameterData("speed_limit", 1),
                    new ParameterData("scroll_speed", 1),
                    new ParameterData("frequency", 1),
                    new ParameterData("distance", 1),
                    new ParameterData("circle_radius", 1)
                }
            },
            {
                "force_over_lifetime", new[]
                {
                    new ParameterData("linear_force", 2),
                    new ParameterData("orbital_force", 1),
                    new ParameterData("radial_force", 1)
                }
            },
            {
                "texture_sheet_animation", new[]
                {
                    new ParameterData("frame_over_time", 1),
                    new ParameterData("cycles", 1)
                }
            },
            {
                "curl_noise", new[]
                {
                    new ParameterData("fieldsize", 2),
                    new ParameterData("strength", 1),
                    new ParameterData("scroll_speed", 1),
                    new ParameterData("frequency", 1)
                }
            },
            {
                "start_velocity", new[]
                {
                    new ParameterData("init_speed", 1),
                    new ParameterData("angle", 1)
                }
            },
            {
                "shape_edge", new[]
                {
                    new ParameterData("direction", 2),
                    new ParameterData("radius", 1),
                    new ParameterData("mode", 1),
                    new ParameterData("spread", 1),
                    new ParameterData("loop_speed", 1),
                    new ParameterData("randomize_direction", 1),
                    new ParameterData("spherize_direction", 1),
                    new ParameterData("randomize_position", 1)
                }
            },
            {
                "shape_edge_easy", new[]
                {
                    new ParameterData("rotation", 1),
                    new ParameterData("radius", 1),
                    new ParameterData("mode", 1),
                    new ParameterData("spread", 1),
                    new ParameterData("loop_speed", 1),
                    new ParameterData("randomize_direction", 1),
                    new ParameterData("spherize_direction", 1),
                    new ParameterData("randomize_position", -1)
                }
            },
            {
                "position_over_noise", new[]
                {
                    new ParameterData("fieldsize", 2),
                    new ParameterData("strength", 1),
                    new ParameterData("scroll_speed", 1),
                    new ParameterData("frequency", 1)
                }
            },
            {
                "spring_force", new[]
                {
                    new ParameterData("center", 2),
                    new ParameterData("center_world_bias", 1),
                    new ParameterData("strength", 1),
                    new ParameterData("damping", 1)
                }
            },
            {
                "radial_velocity", new[]
                {
                    new ParameterData("offset", 2),
                    new ParameterData("speed", 1)
                }
            },
            {
                "start_from_texture", new[]
                {
                    new ParameterData("grid_size", 2),
                    new ParameterData("grid_scale", 2),
                    new ParameterData("offset", 2)
                }
            },
            {
                "shape_rectangle_texture", new[]
                {
                    new ParameterData("rect", 4),
                    new ParameterData("direction", 2),
                    new ParameterData("speed", 1),
                    new ParameterData("rotation", 1),
                    new ParameterData("randomize_direction", 1),
                    new ParameterData("randomize_position", 1),
                    new ParameterData("sampling_texture", 0)
                }
            },
            {
                "maple_color_over_lifetime", new[]
                {
                    new ParameterData("r", 1),
                    new ParameterData("g", 1),
                    new ParameterData("b", 1),
                    new ParameterData("a", 1)
                }
            },
            {
                "limit_velocity_over_lifetime_advanced", new[]
                {
                    new ParameterData("speed_limit", 1),
                    new ParameterData("dampen", 1),
                    new ParameterData("dampen_per_second", 1),
                    new ParameterData("drag", 1),
                    new ParameterData("multiply_by_scale", 1),
                    new ParameterData("multiply_by_velocity", 1)
                }
            },
            // CS5 divides by group_count; the remaining two parameters are multiplied together.
            {
                "texture_sheet_group_animation", new[]
                {
                    new ParameterData("group_count", 1),
                    new ParameterData("frame_over_time", 1),
                    new ParameterData("cycles", 1)
                }
            },
            {
                "shape_concentric_circle", new[]
                {
                    new ParameterData("radius", 1),
                    new ParameterData("number_of_circle", 1),
                    new ParameterData("radius_thickness", 1),
                    new ParameterData("start_angle", 1),
                    new ParameterData("rotation", 1),
                    new ParameterData("arc", 1),
                    new ParameterData("speed", 1),
                    new ParameterData("mode", 1),
                    new ParameterData("spread", 1),
                    new ParameterData("loop_speed", 1),
                    new ParameterData("randomize_direction", 1),
                    new ParameterData("spherize_direction", 1),
                    new ParameterData("randomize_position", 1),
                    new ParameterData("scale", 2)
                }
            }
        };
        internal readonly List<Vector4> Constants = new List<Vector4>();
        internal readonly List<Vector4[]> Curves = new List<Vector4[]>();
        internal int CurveRows => Math.Max(1, this.Curves.Count);

        internal ParticleComputeParameters(ParticleDesc1 description)
        {
            var references = new List<int>();
            this.Add(description.Initializers, references);
            this.Add(description.Updaters, references);
            foreach (var material in description.Materials)
            {
                this.Add(material.Modules, references);
            }
            foreach (int reference in references)
            {
                var value = this.Constants[reference];
                value.Y = (value.Y + 0.5f) / this.CurveRows;
                value.Z = (value.Z + 0.5f) / this.CurveRows;
                this.Constants[reference] = value;
            }
            int required = description.UpdateProgram?.ParameterSlots ?? 0;
            foreach (var material in description.Materials)
            {
                required = Math.Max(required, material.OutputProgram?.ParameterSlots ?? 0);
            }
            if (required > this.Constants.Count)
            {
                System.Diagnostics.Trace.TraceWarning("Particle '{0}': padding missing shader parameters from {1} to {2} float4 slots.", description.Name, this.Constants.Count, required);
            }
            while (this.Constants.Count < Math.Max(1, required))
            {
                this.Constants.Add(Vector4.Zero);
            }
            if (this.Constants.Count > 4096)
            {
                throw new NotSupportedException("Particle parameter buffer exceeds the D3D11 constant-buffer limit.");
            }
        }

        private static IEnumerable<ParticleParameter> ParametersFor(ParticleModule module)
        {
            if (!ModuleParameters.TryGetValue(module.Name, out var order))
            {
                foreach (var parameter in module.OrderedParameters)
                {
                    yield return parameter;
                }
                yield break;
            }
            foreach (string name in module.Parameters.Keys)
            {
                if (!Array.Exists(order, definition => definition.Name == name))
                {
                    throw new NotSupportedException("Unknown particle parameter: " + module.Name + "/" + name);
                }
            }
            foreach (var definition in order)
            {
                if (!module.Parameters.TryGetValue(definition.Name, out var parameter))
                {
                    if (definition.Components < 0)
                    {
                        throw new NotSupportedException("Cannot infer missing particle parameter dimensions: " + module.Name + "/" + definition.Name);
                    }
                    parameter = ParticleParameter.CreateZero(definition.Components);
                }
                yield return parameter;
            }
        }

        private readonly struct ParameterData
        {
            internal ParameterData(string name, int components)
            {
                this.Name = name;
                this.Components = components;
            }

            internal string Name { get; }
            internal int Components { get; }
        }

        private void Add(List<ParticleModule> modules, List<int> references)
        {
            foreach (var module in modules)
            {
                foreach (var parameter in ParametersFor(module))
                {
                    if (parameter.Mode == 4 && parameter.Components == 0)
                    {
                        continue;
                    }
                    int mode = parameter.Mode == 6 ? 0 : parameter.Mode;
                    if (((mode < 0 || mode > 3) && mode != 7) || parameter.Components < 1 || parameter.Components > 4)
                    {
                        throw new NotSupportedException("Unsupported particle parameter format: " + module.Name);
                    }
                    var meta = new Vector4(mode, 0, 0, 0);
                    if (mode == 2 || mode == 3)
                    {
                        meta.Y = this.AddCurve(parameter, 0);
                        meta.Z = mode == 3 ? this.AddCurve(parameter, 1) : meta.Y;
                        references.Add(this.Constants.Count);
                    }
                    else if (parameter.Components == 1)
                    {
                        meta.Y = parameter.Lower.X;
                        meta.Z = parameter.Upper.X;
                    }
                    this.Constants.Add(meta);
                    if (parameter.Components == 2)
                    {
                        this.Constants.Add(new Vector4(parameter.Lower.X, parameter.Lower.Y, parameter.Upper.X, parameter.Upper.Y));
                    }
                    else if (parameter.Components > 2)
                    {
                        this.Constants.Add(parameter.Lower);
                        this.Constants.Add(parameter.Upper);
                    }
                }
            }
        }

        private int AddCurve(ParticleParameter parameter, int set)
        {
            int index = this.Curves.Count;
            var scale = parameter.GetCurveMultiplier(set);
            var samples = new Vector4[Resolution];
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] = parameter.SampleCurve(set, i / (float)(Resolution - 1)) * scale;
            }
            this.Curves.Add(samples);
            return index;
        }
    }
}
