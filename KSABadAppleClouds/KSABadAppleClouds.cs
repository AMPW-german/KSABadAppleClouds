using Brutal.ImGuiApi;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Core;
using HarmonyLib;
using KSA;
using KSA.Atmosphere.Rendering;
using RenderCore;
using StarMap.API;
using Brutal.TextureApi;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System;
using Brutal.StbApi;

namespace KSABadAppleClouds
{
    [StarMapMod]
    public class KSABadAppleClouds
    {
        public Dictionary<int, SimpleVkTexture> frames = new Dictionary<int, SimpleVkTexture> { };

        [StarMapBeforeMain]
        public void Setup()
        {
            string[] framePathStrings = Directory.GetFiles(Path.Combine(ModLibrary.LocalModsFolderPath, "KSABadAppleClouds", "Frames"), "*.png");
            totalFrames = framePathStrings.Length;
            framePaths = framePathStrings.ToDictionary(p => int.Parse(Path.GetFileNameWithoutExtension(p).Replace("frame_", "")), p => p);

            var harmony = new Harmony("KSABadAppleClouds");
            harmony.PatchAll();
        }

        public bool active = false;
        public bool animate = false;
        public bool manualStep = true;
        public bool timeBasedAnimation = false; // Choose the frame based on the passed time or based on the frame number
        public int totalFrames;
        public int frameNum = 1;
        public double time = 0.1;
        bool loaded = false;
        Dictionary<int, string> framePaths;
        Renderer renderer;
        TextureLoadInfos textureLoadInfos;

        int loadAheadFrames = 10;
        int lastLoadedFrame = 1;

        [StarMapAfterGui]
        public unsafe void OnFrame(double dt)
        {
            if (!loaded)
            {
                loaded = true;

                for (int i = lastLoadedFrame; i < framePaths.Count && i < lastLoadedFrame + loadAheadFrames; i++)
                {
                    Console.WriteLine($"Loading frame {i}: {framePaths[i]}");

                    renderer = Program.GetRenderer();
                    Device device = renderer.Device;
                    using (StagingPool stagingPool = renderer.Device.CreateStagingPool(renderer.Graphics, 1))
                    {
                        textureLoadInfos = TextureAsset.LoadOptions(VkFormat.R8G8B8A8UNorm, Brutal.KtxApi.KtxTranscodeFmt.Rgba32);

                        TextureAsset textureAsset = new TextureAsset(framePaths[i], textureLoadInfos);

                        TextureDescriptor textureDescriptor = TextureDescriptor.FromTexture(textureAsset.Texture);
                        SimpleVkTexture.CreateOptions createOptions = new SimpleVkTexture.CreateOptions(0, SimpleVkTexture.CreateOptions.ReductionMethod.None, false);

                        frames[i] = new SimpleVkTexture((IImageAllocator)device, stagingPool, textureAsset, createOptions);
                    }
                }
                lastLoadedFrame += loadAheadFrames;
            }

            if (active)
            {
                if (Patches.assetTexture == null || !animate)
                {
                    Patches.assetTexture = ModLibrary.Get<TextureReference>("BadApple_Test");
                }
                else if (manualStep)
                {
                    //System.Console.WriteLine($"BadAppleClouds: frame {frameNum}");

                    if (frameNum + 2 >= lastLoadedFrame)
                    {
                        //System.Console.WriteLine("BadAppleClouds: clearing old frames");

                        loaded = false;

                        // Add logging to verify disposal and ensure proper cleanup
                        foreach (var item in frames.Where(f => f.Key < frameNum).ToList())
                        {
                            //System.Console.WriteLine($"Disposing frame {item.Key}");
                            item.Value.Dispose();
                            frames.Remove(item.Key);
                        }
                    }
                    else if (frameNum + 1 >= totalFrames)
                    {
                        //System.Console.WriteLine("BadAppleClouds: resetting frames");

                        frameNum %= totalFrames;

                        lastLoadedFrame = 1;

                        foreach (var item in frames.ToList())
                        {
                            item.Value.Dispose();
                            frames.Remove(item.Key);
                        }
                    }

                    Patches.assetTexture = frames[frameNum];
                }
                else
                {
                    if (timeBasedAnimation)
                    {
                        time += dt;
                        frameNum = Math.Max((int)(time * 30), 1); // 30 fps
                    }
                    else
                    {
                        frameNum = (frameNum + 1);
                    }
                    // Can't use the built in texture loader because it has a texture limit which is too small
                    //Patches.assetTexture = ModLibrary.Get<TextureReference>($"BadAppleFrame{frameNum:D4}");

                    //System.Console.WriteLine($"BadAppleClouds: frame {frameNum}");

                    if (frameNum + 2 >= lastLoadedFrame)
                    {
                        //System.Console.WriteLine("BadAppleClouds: clearing old frames");

                        loaded = false;

                        foreach (var item in frames.Where(f => f.Key < frameNum).ToList())
                        {
                            //item.Value.Dispose();
                            frames.Remove(item.Key);
                        }
                    }
                    else if (frameNum + 1 > totalFrames)
                    {
                        //System.Console.WriteLine("BadAppleClouds: resetting frames");

                        frameNum %= totalFrames;

                        lastLoadedFrame = 1;

                        foreach (var item in frames.ToList())
                        {
                            item.Value.Dispose();
                            frames.Remove(item.Key);
                        }
                    }

                    if (frames.ContainsKey(frameNum))
                    {
                        Patches.assetTexture = frames[frameNum];
                    }
                }
            }

            Patches.activate = active;

            if (ImGui.Begin("Bad Apple Clouds"))
            {
                ImGui.Text($"Frame: {frameNum}/{totalFrames}");
                ImGui.Text($"active: {active}, animate: {animate}, manualStep: {manualStep}, timeBasedAnimation: {timeBasedAnimation}");

                if (ImGui.Button("Button")) active = !active;
                if (ImGui.Button("Animate")) animate = !animate && active;
                if (ImGui.Button("Manual Step")) manualStep = !manualStep && active;
                if (manualStep)
                {
                    if (ImGui.Button("Previous Frame")) frameNum = Math.Max(frameNum - 1, 1);
                    if (ImGui.Button("Next Frame")) frameNum = Math.Min(frameNum + 1, totalFrames - 1);
                }
                if (ImGui.Button("Time Based Animation")) timeBasedAnimation = true;
                if (ImGui.Button("Frame Based Animation")) timeBasedAnimation = false;
                if (ImGui.Button("Reset"))
                {
                    frameNum = 1;
                    time = 0.1;

                    foreach (var item in frames.ToList())
                    {
                        //item.Value.Dispose();
                        frames.Remove(item.Key);
                    }
                    loaded = false;
                    lastLoadedFrame = 1;
                }

                ImGui.ColorEdit4("Color", ref Patches.color);
                ImGui.SliderFloat("Latitude", ref Patches.region.X, 0.0f + Patches.region.Z, 1.0f - Patches.region.Z);
                ImGui.SliderFloat("Longitude", ref Patches.region.Y, 0.0f + Patches.region.Z, 1.0f - Patches.region.Z);
                ImGui.SliderFloat("Size", ref Patches.region.Z, 0.01f, 0.5f);

                ImGui.InputFloat3("Region2", ref Patches.region);

                //ImGui.SliderInt("Layer Index", ref Patches.layerIndex, 0, Patches.cloudLayerReferences.Count - 1);


                // Show a table with the captured cloudLayerReferences and their indexes
                ImGui.BeginTable("CloudLayerReferences", 3);
                ImGui.TableNextRow();
                ImGui.TableSetColumnIndex(0);
                ImGui.Text("Index");
                ImGui.TableSetColumnIndex(1);
                ImGui.Text("CloudLayerReference");
                ImGui.TableSetColumnIndex(2);
                ImGui.Text("Active");
                for (int i = 0; i < Patches.cloudLayerReferences.Count; i++)
                {
                    ImGui.TableNextRow();
                    ImGui.TableSetColumnIndex(0);
                    ImGui.Text(i.ToString());
                    ImGui.TableSetColumnIndex(1);
                    ImGui.Text(Patches.cloudLayerReferences[i].Id);
                    ImGui.TableSetColumnIndex(2);

                    if (Patches.layerIndexes.ContainsKey(i))
                    {
                        bool layerActive = Patches.layerIndexes[i];
                        ImGui.Checkbox($"Activate##{i}", ref layerActive);
                        Patches.layerIndexes[i] = layerActive;
                    }
                    else
                    {
                        bool newBool = false;
                        ImGui.Checkbox($"Activate##{i}", ref newBool);
                        Patches.layerIndexes.Add(i, newBool);
                        Patches.reset.Add(i, false);
                    }


                }
                ImGui.EndTable();
            }
            ImGui.End();
        }
    }
}
