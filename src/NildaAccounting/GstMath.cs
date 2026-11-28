namespace NildaAccounting;
public record GstAmounts(decimal Cgst,decimal Sgst,decimal Igst,decimal Cess,decimal Total);
public static class GstMath {
public static GstAmounts Calculate(decimal value,decimal rate,decimal cess,bool interstate){
if(value<0||rate<0||rate>100||cess<0)throw new ArgumentException("Invalid tax inputs.");
decimal R(decimal x)=>decimal.Round(x,2,MidpointRounding.AwayFromZero);
var half=interstate?0:R(value*rate/200);var igst=interstate?R(value*rate/100):0;var c=R(value*cess/100);return new(half,half,igst,c,value+half+half+igst+c);}
}