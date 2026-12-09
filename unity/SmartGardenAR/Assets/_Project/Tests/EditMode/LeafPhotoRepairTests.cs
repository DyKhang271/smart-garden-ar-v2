using System;
using System.Linq;
using NUnit.Framework;
using SmartGarden.Twin;
using UnityEngine;

namespace SmartGarden.Tests
{
    public class LeafPhotoRepairTests
    {
        Texture2D texture;
        Texture2D Fresh()
        {
            texture = new Texture2D(64,64,TextureFormat.RGBA32,false);
            var pixels = Enumerable.Repeat(new Color32(75,120,40,255),4096).ToArray();
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)
                if(x<2||y<2||x>=62||y>=62)pixels[y*64+x]=new Color32(0,0,0,0);
            for(int i=0;i<9;i++)pixels[32*64+10+i*4]=new Color32((byte)(190+i),205,210,0);
            texture.SetPixels32(pixels);texture.Apply();return texture;
        }
        [TearDown] public void Cleanup(){if(texture)UnityEngine.Object.DestroyImmediate(texture);}
        [Test] public void ClosedRegionPreservesRgbAndUndoRestoresExactPixels()
        {
            var t=Fresh();var before=t.GetPixels32();var session=new LeafPhotoRepairSession(t);
            Assert.That(session.TryRestore(new Vector2(10.5f/64,32.5f/64),out _),Is.True);
            var repaired=t.GetPixels32();Assert.That(repaired[32*64+10],Is.EqualTo(new Color32(190,205,210,255)));
            Assert.That(session.Undo(),Is.True);Assert.That(t.GetPixels32(),Is.EqualTo(before));
        }
        [Test] public void ExteriorOpaqueAndOutOfRangeClicksNeverPaintBackground()
        {
            var t=Fresh();var before=t.GetPixels32();var session=new LeafPhotoRepairSession(t);
            Assert.That(session.TryRestore(Vector2.one*.001f,out var status),Is.False);Assert.That(status,Does.Contain("nền ngoài lá"));
            Assert.That(session.TryRestore(Vector2.one*.5f,out _),Is.False);Assert.That(session.TryRestore(Vector2.one,out _),Is.False);
            Assert.That(session.UndoCount,Is.Zero);Assert.That(t.GetPixels32(),Is.EqualTo(before));
        }
        [Test] public void UndoStoresOnlyEightRegionsAndMapsAcrossRotation()
        {
            var t=Fresh();var session=new LeafPhotoRepairSession(t);
            for(int i=0;i<9;i++)Assert.That(session.TryRestore(new Vector2((10+i*4+.5f)/64,32.5f/64),out _),Is.True);
            Assert.That(session.UndoCount,Is.EqualTo(8));var pixels=t.GetPixels32();Array.Reverse(pixels);t.SetPixels32(pixels);t.Apply();session.Rotated180();
            for(int i=0;i<8;i++)Assert.That(session.Undo(),Is.True);
            var after=t.GetPixels32();Assert.That(after[4095-(32*64+10)].a,Is.EqualTo(255),"Oldest ninth region has left the bounded history");
            for(int i=1;i<9;i++)Assert.That(after[4095-(32*64+10+i*4)].a,Is.Zero);
            session.Clear();Assert.That(session.UndoCount,Is.Zero);
        }
        [Test] public void BackgroundConnectedRegionIsRejectedEvenWhenTappedFarFromBorder()
        {
            var t=Fresh();var pixels=t.GetPixels32();for(int x=0;x<=10;x++)pixels[32*64+x].a=0;t.SetPixels32(pixels);t.Apply();
            var session=new LeafPhotoRepairSession(t);Assert.That(session.TryRestore(new Vector2(10.5f/64,32.5f/64),out _),Is.False);Assert.That(t.GetPixels32(),Is.EqualTo(pixels));
        }
    }
}
