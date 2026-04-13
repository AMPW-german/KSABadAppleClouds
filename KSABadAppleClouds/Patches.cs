using Brutal.Numerics;
using Brutal.VulkanApi;
using HarmonyLib;
using KSA;
using KSA.Atmosphere.Rendering;
using KSA.Atmosphere.Rendering.ShaderStructs;
using KSA.Rendering;
using RenderCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace KSABadAppleClouds
{
    [HarmonyPatch]
    internal static class Patches
    {
        public static List<CloudLayerReference> cloudLayerReferences = [];
        public static Dictionary<int, SimpleVkTexture> textureCopies = [];

        public static bool activate = false;

        public static float4 color = new(0f, 0f, 0f, 0f);
        public static float3 region = new(0.367f, 0.227f, 0.2f);
        public static Dictionary<int, bool> layerIndexes = [];

        public static TextureAsset asset;
        public static SimpleVkTexture assetTexture;
        public static Dictionary<int, bool> reset = new Dictionary<int, bool>();

        [HarmonyPatch(typeof(CloudRenderer), nameof(CloudRenderer.RenderWithCompute)), HarmonyPostfix]
        internal static unsafe void CloudRendererRenderWithComputePostfix(CloudRenderer __instance, AtmosphericBody atmosphericBody, CommandBuffer inCommandBuffer, Viewport inViewport, int frameIndex, int frameNumber, VkDescriptorSet atmosphereLutsSet, AtmosphereData atmospherePushConstant, double frameDeltaTime)
        {
            layerIndexes.ToList().ForEach(kvp =>
            {
                int index = kvp.Key;
                if (cloudLayerReferences.Count <= index) return;
                CloudLayerReference cloudref = cloudLayerReferences[index];
                if (cloudref.Texture == null) return;
                SimpleVkTexture tex = cloudref.Texture.Texture;
                if (tex == null) return;

                if (!textureCopies.ContainsKey(index))
                {
                    SimpleVkTexture copy = new($"KSABadAppleCloudsCloudTextureCopy{index}", Program.GetRenderer().Device, tex.Width, tex.Height, tex.Depth, tex.Format, tex.MipMapCount, tex.ArrayLayerCount, tex.IsCubeMap);

                    VkOffset3D_2 inArea = new();
                    inArea[0] = new VkOffset3D { X = 0, Y = 0, Z = 0 };
                    inArea[1] = new VkOffset3D { X = tex.Width, Y = tex.Height, Z = 1 };

                    VkOffset3D_2 targetArea = new();
                    targetArea[0] = new VkOffset3D { X = 0, Y = 0, Z = 0 };
                    targetArea[1] = new VkOffset3D { X = tex.Width, Y = tex.Height, Z = 1 };

                    ReadOnlySpan<VkImageBlit> blits = stackalloc VkImageBlit[1]
                    {
                        new VkImageBlit
                        {
                            SrcSubresource = new VkImageSubresourceLayers
                            {
                                AspectMask = VkImageAspectFlags.ColorBit,
                                MipLevel = 0,
                                BaseArrayLayer = 0,
                                LayerCount = 1
                            },
                            SrcOffsets = inArea,
                            DstSubresource = new VkImageSubresourceLayers
                            {
                                AspectMask = VkImageAspectFlags.ColorBit,
                                MipLevel = 0,
                                BaseArrayLayer = 0,
                                LayerCount = 1
                            },
                            DstOffsets = targetArea
                        }
                    };

                    inCommandBuffer.BlitImage(
                        tex.Image,
                        VkImageLayout.TransferSrcOptimal,
                        copy.Image,
                        VkImageLayout.TransferDstOptimal,
                        blits,
                        VkFilter.Linear
                    );

                    textureCopies[index] = copy;
                }

                if (activate && kvp.Value)
                {
                    reset[kvp.Key] = false;

                    SimpleVkTexture copy = textureCopies[index];

                    VkOffset3D_2 resetInArea = new();
                    resetInArea[0] = new VkOffset3D { X = 0, Y = 0, Z = 0 };
                    resetInArea[1] = new VkOffset3D { X = tex.Width, Y = tex.Height, Z = 1 };

                    VkOffset3D_2 resetTargetArea = new();
                    resetTargetArea[0] = new VkOffset3D { X = 0, Y = 0, Z = 0 };
                    resetTargetArea[1] = new VkOffset3D { X = tex.Width, Y = tex.Height, Z = 1 };

                    ReadOnlySpan<VkImageBlit> resetBlits = stackalloc VkImageBlit[1]
                    {
                    new VkImageBlit
                    {
                        SrcSubresource = new VkImageSubresourceLayers
                        {
                            AspectMask = VkImageAspectFlags.ColorBit,
                            MipLevel = 0,
                            BaseArrayLayer = 0,
                            LayerCount = 1
                        },
                        SrcOffsets = resetInArea,
                        DstSubresource = new VkImageSubresourceLayers
                        {
                            AspectMask = VkImageAspectFlags.ColorBit,
                            MipLevel = 0,
                            BaseArrayLayer = 0,
                            LayerCount = 1
                        },
                        DstOffsets = resetTargetArea
                    }
                };

                    inCommandBuffer.BlitImage(
                        copy.Image,
                        VkImageLayout.TransferSrcOptimal,
                        tex.Image,
                        VkImageLayout.TransferDstOptimal,
                        resetBlits,
                        VkFilter.Linear
                    );

                    VkClearColorValue* clearColorValue = stackalloc VkClearColorValue[1];
                    clearColorValue[0] = new VkClearColorValue { Float32 = color };

                    // Clear still works -> blit isn't working because of compression!!!
                    //ReadOnlySpan<VkImageSubresourceRange> subresourceRanges = stackalloc VkImageSubresourceRange[1]
                    //{
                    //    new VkImageSubresourceRange
                    //    {
                    //        AspectMask = VkImageAspectFlags.ColorBit,
                    //        BaseMipLevel = 0,
                    //        LevelCount = tex.MipMapCount,
                    //        BaseArrayLayer = 0,
                    //        LayerCount = tex.ArrayLayerCount
                    //    }
                    //};

                    //inCommandBuffer.ClearColorImage(tex.Image, VkImageLayout.TransferDstOptimal, clearColorValue, subresourceRanges);

                    if (assetTexture == null) return;

                    // Convert assetTexture from shader read layout to transfer src optimal layout
                    inCommandBuffer.TransitionImages2([
                        new ImageTransition(
                        assetTexture.Image,
                        ImageBarrierInfo.Presets.ColorAttachmentRead,
                        ImageBarrierInfo.Presets.TransferSrc
                )]);


                    VkOffset3D_2 inArea = new();
                    inArea[0] = new VkOffset3D { X = 0, Y = 0, Z = 0 };
                    inArea[1] = new VkOffset3D { X = assetTexture.Width, Y = assetTexture.Height, Z = 1 };

                    VkOffset3D_2 targetArea = new();
                    targetArea[0] = new VkOffset3D { X = (int)(tex.Width * region.X), Y = (int)(tex.Height * region.Y), Z = 0 };
                    targetArea[1] = new VkOffset3D { X = (int)((tex.Width * region.X) + (tex.Height * region.Z * ((double)assetTexture.Width / assetTexture.Height))), Y = (int)(tex.Height * (region.Y + region.Z)), Z = 1 };

                    ReadOnlySpan<VkImageBlit> blits = stackalloc VkImageBlit[1]
                    {
                    new VkImageBlit
                    {
                        SrcSubresource = new VkImageSubresourceLayers
                        {
                            AspectMask = VkImageAspectFlags.ColorBit,
                            MipLevel = 0,
                            BaseArrayLayer = 0,
                            LayerCount = 1
                        },
                        SrcOffsets = inArea,
                        DstSubresource = new VkImageSubresourceLayers
                        {
                            AspectMask = VkImageAspectFlags.ColorBit,
                            MipLevel = 0,
                            BaseArrayLayer = 0,
                            LayerCount = 1
                        },
                        DstOffsets = targetArea
                    }
                };

                    inCommandBuffer.BlitImage(
                        assetTexture.Image,
                        VkImageLayout.TransferSrcOptimal,
                        tex.Image,
                        VkImageLayout.TransferDstOptimal,
                        blits,
                        VkFilter.Linear
                    );
                }
                else if (!reset[kvp.Key])
                {
                    reset[kvp.Key] = true;
                    SimpleVkTexture copy = textureCopies[index];

                    VkOffset3D_2 inArea = new();
                    inArea[0] = new VkOffset3D { X = 0, Y = 0, Z = 0 };
                    inArea[1] = new VkOffset3D { X = tex.Width, Y = tex.Height, Z = 1 };

                    VkOffset3D_2 targetArea = new();
                    targetArea[0] = new VkOffset3D { X = 0, Y = 0, Z = 0 };
                    targetArea[1] = new VkOffset3D { X = tex.Width, Y = tex.Height, Z = 1 };

                    ReadOnlySpan<VkImageBlit> blits = stackalloc VkImageBlit[1]
                    {
                    new VkImageBlit
                    {
                        SrcSubresource = new VkImageSubresourceLayers
                        {
                            AspectMask = VkImageAspectFlags.ColorBit,
                            MipLevel = 0,
                            BaseArrayLayer = 0,
                            LayerCount = 1
                        },
                        SrcOffsets = inArea,
                        DstSubresource = new VkImageSubresourceLayers
                        {
                            AspectMask = VkImageAspectFlags.ColorBit,
                            MipLevel = 0,
                            BaseArrayLayer = 0,
                            LayerCount = 1
                        },
                        DstOffsets = targetArea
                    }
                };

                    inCommandBuffer.BlitImage(
                        copy.Image,
                        VkImageLayout.TransferSrcOptimal,
                        tex.Image,
                        VkImageLayout.TransferDstOptimal,
                        blits,
                        VkFilter.Linear
                    );

                }
            });

        }

        // Set the instance of the CloudRenderer to our static variable so we can access it in the OnFrame method
        [HarmonyPatch(typeof(CloudLayerReference))]
        public class CloudLayerReferenceConstructorPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                return typeof(CloudLayerReference).GetConstructors(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            }

            public static void Postfix(CloudLayerReference __instance)
            {
                cloudLayerReferences.Add(__instance);
            }
        }

        // Thow an exception in the TextureReference.Bind method to get the stack trace
        //[HarmonyPatch(typeof(TextureReference), nameof(TextureReference.Bind)), HarmonyPrefix]
        //public static void TextureReferenceBindPreFix()
        //{
        //    throw new Exception("TextureReference.Bind called");
        //}


        // CloudLayerReference -> Texture // contains the cloud shapes so we need to override it with our own texture
        // CloudLayerRenderData.Create -> VkDescriptorSet with Texture at index 0

        // Replacing the VkDescriptorImageInfo in the Utils method seems to be complicated since I want to keep the original content
        // Maybe I can 

        // Add postfix to create method to set a bool to intercept the next Utils.WriteDescriptorSets call and safe the texture to a static variable, then in the RenderWithCompute postfix, clear the texture with a color based on the throttle value of the rocket

        //    public static List<VkDescriptorImageInfo> cloudImages = new List<VkDescriptorImageInfo>();

        //    public static bool cloudLayerRenderDateCall = false;

        //    [HarmonyPatch(typeof(CloudLayerRenderData), nameof(CloudLayerRenderData.Create)), HarmonyPrefix]
        //    internal unsafe static void CloudLayerRenderDataCreatePreFix()
        //    {
        //        cloudLayerRenderDateCall = true;
        //    }

        //    [HarmonyPatch(typeof(Utils), nameof(Utils.WriteDescriptorSets)), HarmonyPrefix]
        //    internal unsafe static void UtilsWriteDescriptorSetsPreFix(VkDescriptorSet dstSet,
        //Span<VkDescriptorImageInfo> storageImageInfos,
        //Span<VkDescriptorImageInfo> imageSamplerInfos,
        //Span<VkDescriptorBufferInfo> bufferInfos,
        //Span<VkDescriptorBufferInfo> dynamicBufferInfos,
        //Span<VkDescriptorBufferInfo> storageBufferInfos,
        //Renderer renderer
        //        )
        //    {
        //        if (!cloudLayerRenderDateCall) return;

        //        cloudLayerRenderDateCall = false;

        //        if (imageSamplerInfos.Length > 0)
        //        {
        //            cloudImages.Add(imageSamplerInfos[0]);
        //        }
        //    }
    }
}
