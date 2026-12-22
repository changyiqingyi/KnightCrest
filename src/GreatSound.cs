using System;
using System.IO;

namespace KnightCrest.Combat;

// Optional local recording. No game samples are stored in source or in the assembly.
internal static class GreatSound
{
    internal const int Rate=44100;
    internal static float[] Read(string path) => Decode(path,Rate*2/5);
    internal const int CoreFrames=80768;
    internal static float[] ReadCore(string path) => Decode(path,CoreFrames*2);
    private static float[] Decode(string path,int count)
    {
        using var file=File.OpenRead(path);
        if(file.Length!=2*count)throw new InvalidDataException("Invalid PCM16 length");
        using var reader=new BinaryReader(file);
        var samples=new float[count];
        for(int i=0;i<count;i++)samples[i]=reader.ReadInt16()/32768f;
        return samples;
    }
}
