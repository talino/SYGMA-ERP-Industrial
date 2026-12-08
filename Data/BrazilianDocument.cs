using System.Text.RegularExpressions;
namespace SYGMA.Desktop.Data;

public static class BrazilianDocument
{
    public static bool IsValid(string document,string personType)
    {
        if(personType=="FISICA")
        {
            if(!Regex.IsMatch(document,@"\A[0-9]{11}\z")||document.All(c=>c==document[0]))return false;
            return Check(document,9,Enumerable.Range(2,9).Reverse().ToArray())&&Check(document,10,Enumerable.Range(2,10).Reverse().ToArray());
        }
        if(personType!="JURIDICA"||!Regex.IsMatch(document,@"\A[A-Z0-9]{12}[0-9]{2}\z")||document.All(c=>c==document[0]))return false;
        return Check(document,12,[5,4,3,2,9,8,7,6,5,4,3,2])&&Check(document,13,[6,5,4,3,2,9,8,7,6,5,4,3,2]);
    }
    private static bool Check(string s,int n,int[] weights)
    {
        int sum=0;for(int i=0;i<n;i++)sum+=(s[i]-'0')*weights[i];
        int remainder=sum%11;return s[n]-'0'==(remainder<2?0:11-remainder);
    }
}
