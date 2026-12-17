using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace CuratorStudy
{
    // Wire format: PCM16 mono at 16 kHz. Responses may be PCM16/24/32 or IEEE float WAV.
    public static class VoiceWave
    {
        public static byte[] Encode(byte[] pcm, int rate=16000)
        {
            if(pcm==null || pcm.Length%2!=0 || rate<8000 || rate>48000) throw new ArgumentException("Invalid PCM");
            using(var stream=new MemoryStream()) using(var writer=new BinaryWriter(stream))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+pcm.Length);writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(pcm.Length);writer.Write(pcm);return stream.ToArray();
            }
        }
        public static AudioClip Decode(byte[] wav)
        {
            if(wav==null || wav.Length<44 || wav.Length>8*1024*1024 || Encoding.ASCII.GetString(wav,0,4)!="RIFF" || Encoding.ASCII.GetString(wav,8,4)!="WAVE") throw new InvalidDataException("Invalid voice WAV");
            int format=0,channels=0,rate=0,bits=0,offset=0,size=0,align=0;
            for(int at=12;at+8<=wav.Length;)
            {
                string tag=Encoding.ASCII.GetString(wav,at,4);int length=BitConverter.ToInt32(wav,at+4);at+=8;
                if(length<0 || length>wav.Length-at) throw new InvalidDataException("Truncated voice WAV");
                if(tag=="fmt " && length>=16) {format=BitConverter.ToUInt16(wav,at);channels=BitConverter.ToUInt16(wav,at+2);rate=BitConverter.ToInt32(wav,at+4);align=BitConverter.ToUInt16(wav,at+12);bits=BitConverter.ToUInt16(wav,at+14);}
                if(tag=="data") {offset=at;size=length;}
                at+=length+(length&1);
            }
            int bytes=bits/8;
            if(channels<1 || channels>2 || rate<8000 || rate>48000 || !(format==1 && (bits==16 || bits==24 || bits==32) || format==3 && bits==32) || align!=channels*bytes || size<=0 || size%align!=0 || size/(double)align/rate>90) throw new InvalidDataException("Unsupported voice WAV");
            int count=size/bytes;float[] samples=new float[count];float peak=0;
            for(int i=0;i<count;i++)
            {
                int p=offset+i*bytes;float sample;
                if(format==3) sample=BitConverter.ToSingle(wav,p);
                else if(bits==16) sample=BitConverter.ToInt16(wav,p)/32768f;
                else if(bits==24) {int value=wav[p]|wav[p+1]<<8|wav[p+2]<<16;if((value&0x800000)!=0)value|=unchecked((int)0xFF000000);sample=value/8388608f;}
                else sample=BitConverter.ToInt32(wav,p)/2147483648f;
                if(float.IsNaN(sample) || float.IsInfinity(sample)) throw new InvalidDataException("Invalid voice sample");
                samples[i]=Mathf.Clamp(sample,-1f,1f);peak=Mathf.Max(peak,Mathf.Abs(samples[i]));
            }
            // Preserve dynamics; only lift a quiet response and keep 8% peak headroom.
            float gain=peak>.001f?Mathf.Min(2f,.92f/peak):1f;
            for(int i=0;i<samples.Length;i++) samples[i]*=gain;
            AudioClip clip=AudioClip.Create("ArabicOnlineReply",count/channels,channels,rate,false);clip.SetData(samples,0);return clip;
        }
    }
}
