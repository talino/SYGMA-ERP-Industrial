using System.IO;
using System.Security.Cryptography;
using System.Text;
namespace SYGMA.Desktop.Services;

// Portable envelope: magic (8), salt (16), nonce (12), tag (16), ciphertext.
// Fixed KDF parameters per format version. The header is authenticated as AAD.
internal static class ProtectedBackup
{
    private static readonly byte[] Magic=Encoding.ASCII.GetBytes("SYGMAB01");
    private const int HeaderSize=36,TagSize=16,MaxBytes=64*1024*1024;
    private static byte[] Key(string password,ReadOnlySpan<byte> salt)=>Rfc2898DeriveBytes.Pbkdf2(password,salt.ToArray(),600000,HashAlgorithmName.SHA256,32);
    internal static void Encrypt(string input,string output,string password)
    {
        if(password.Length<12||password.Length>128)throw new ArgumentException("Use uma senha de backup com 12 a 128 caracteres.");
        using var source=File.OpenRead(input);if(source.Length<=0||source.Length>MaxBytes)throw new IOException("Backup protegido limitado a 64 MiB compactados.");
        byte[] header=new byte[HeaderSize];Magic.CopyTo(header,0);RandomNumberGenerator.Fill(header.AsSpan(8,16));RandomNumberGenerator.Fill(header.AsSpan(24,12));
        byte[] plain=new byte[(int)source.Length],cipher=new byte[plain.Length],tag=new byte[TagSize],key=Key(password,header.AsSpan(8,16));
        try{source.ReadExactly(plain);using var aes=new AesGcm(key,TagSize);aes.Encrypt(header.AsSpan(24,12),plain,cipher,tag,header);using var target=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None);target.Write(header);target.Write(tag);target.Write(cipher);target.Flush(true);}
        finally{CryptographicOperations.ZeroMemory(key);CryptographicOperations.ZeroMemory(plain);}
    }
    internal static void Decrypt(string input,string output,string password)
    {
        if(password.Length>128)throw new ArgumentException("Senha inválida.");
        using var source=File.OpenRead(input);long length=source.Length-HeaderSize-TagSize;if(length<=0||length>MaxBytes)throw new InvalidDataException("Tamanho do backup protegido inválido.");
        byte[] header=new byte[HeaderSize],tag=new byte[TagSize],cipher=new byte[(int)length],plain=new byte[(int)length];source.ReadExactly(header);if(!header.AsSpan(0,8).SequenceEqual(Magic))throw new InvalidDataException("Formato de backup protegido desconhecido.");source.ReadExactly(tag);source.ReadExactly(cipher);
        byte[] key=Key(password,header.AsSpan(8,16));
        try{using var aes=new AesGcm(key,TagSize);try{aes.Decrypt(header.AsSpan(24,12),cipher,tag,plain,header);}catch(CryptographicException){throw new InvalidDataException("Senha incorreta ou backup protegido alterado.");}using var target=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None);target.Write(plain);target.Flush(true);}
        finally{CryptographicOperations.ZeroMemory(key);CryptographicOperations.ZeroMemory(plain);}
    }
}
