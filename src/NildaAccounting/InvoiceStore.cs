using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
namespace NildaAccounting;
public record GstDocument(DateTime Date,string Direction,string Number,string Gstin,string Pos,string Hsn,string Classification,decimal Value,decimal Rate,decimal CessRate,bool Interstate,long Party);
public sealed partial class AccountingStore {
public void SaveInvoice(GstDocument d){
if(d.Value<=0||d.Value!=decimal.Round(d.Value,2)||string.IsNullOrWhiteSpace(d.Number)||d.Number.Length>80||!Regex.IsMatch(d.Pos,@"^[0-9]{2}$")||!Regex.IsMatch(d.Hsn,@"^[0-9]{4,8}$")||(!string.IsNullOrEmpty(d.Gstin)&&!Regex.IsMatch(d.Gstin,@"^[0-9A-Z]{15}$")))throw new ArgumentException("Enter valid invoice number, taxable value, state code, HSN and GSTIN.");
if(d.Direction!="Sale"&&d.Direction!="Purchase")throw new ArgumentException("Invalid direction.");
if(d.Classification!="Domestic taxable"&&d.Classification!="Nil/exempt"&&d.Classification!="Non-GST"&&d.Classification!="Export LUT"&&d.Classification!="SEZ LUT"&&d.Classification!="Export with tax"&&d.Classification!="SEZ with tax")throw new ArgumentException("Unsupported classification.");
if((d.Classification is "Nil/exempt" or "Non-GST" or "Export LUT" or "SEZ LUT")&&(d.Rate!=0||d.CessRate!=0))throw new ArgumentException("Non-taxable invoices must have zero tax.");
var sale=d.Direction=="Sale";if((d.Classification.StartsWith("Export")||d.Classification.StartsWith("SEZ"))&&(!sale||!d.Interstate))throw new ArgumentException("Export/SEZ requires outward interstate classification.");if(!sale&&d.Gstin.Length!=15)throw new ArgumentException("Registered supplier GSTIN required for this purchase workflow.");
var accounts=Accounts();long Id(string name)=>accounts.Single(a=>a.Name==name).Id;
var party=accounts.Single(a=>a.Id==d.Party);
if(sale?party.Category!="Asset":party.Category!="Liability"&&party.Name!="Cash"&&party.Name!="Bank")throw new ArgumentException("Select a receivable/cash asset for sales or payable/cash/bank for purchases.");
var t=GstMath.Calculate(d.Value,d.Rate,d.CessRate,d.Interstate);
var lines=new List<Posting>{sale?new(d.Party,t.Total,0):new(d.Party,0,t.Total),sale?new(Id("Sales"),0,d.Value):new(Id("Purchases"),d.Value,0)};
foreach(var (name,amount) in new[]{("CGST",t.Cgst),("SGST",t.Sgst),("IGST",t.Igst),("Cess",t.Cess)})if(amount>0)lines.Add(sale?new(Id("Output "+name),0,amount):new(Id("Input "+name+" pending review"),amount,0));
PostCompoundCore(d.Date,sale?"Sales":"Purchase","GST invoice "+d.Number,lines,(db,tx,id)=>{
using var cmd=db.CreateCommand();cmd.Transaction=tx;cmd.CommandText="INSERT INTO gst_documents(header_id,docdate,direction,docno,gstin,pos,hsn,classification,taxable,rate,igst,cgst,sgst,cess) VALUES(@id,@date,@dir,@no,@gst,@pos,@hsn,@class,@v,@rate,@i,@c,@s,@cess)";
foreach(var (k,v) in new (string,object)[]{("@id",id),("@date",d.Date.Date),("@dir",d.Direction),("@no",d.Number.Trim()),("@gst",d.Gstin),("@pos",d.Pos),("@hsn",d.Hsn),("@class",d.Classification),("@v",d.Value),("@rate",d.Rate),("@i",t.Igst),("@c",t.Cgst),("@s",t.Sgst),("@cess",t.Cess)})cmd.Parameters.AddWithValue(k,v);cmd.ExecuteNonQuery();});
}
public DataTable GstDocuments(DateTime from,DateTime to)=>Query("SELECT header_id AS ID,docdate AS Date,direction AS Direction,docno AS Invoice,gstin AS GSTIN,pos AS POS,hsn AS HSN,classification AS Classification,taxable AS Taxable,rate AS Rate,igst AS IGST,cgst AS CGST,sgst AS SGST,cess AS Cess FROM gst_documents WHERE docdate BETWEEN @f AND @t ORDER BY docdate,id",("@f",from.Date),("@t",to.Date));
public void StockMove(string sku,string item,DateTime date,decimal qty,decimal cost,string notes){if(string.IsNullOrWhiteSpace(sku)||string.IsNullOrWhiteSpace(item)||qty==0||cost<0||decimal.Round(qty,3)!=qty)throw new ArgumentException("Enter SKU, item and non-zero quantity.");Execute("INSERT INTO stock_moves(sku,item,move_date,quantity,unit_cost,notes) VALUES(@s,@i,@d,@q,@c,@n)",("@s",sku.Trim()),("@i",item.Trim()),("@d",date.Date),("@q",qty),("@c",cost),("@n",notes));}
public void TagFlow(long voucher,string category){if(!new[]{"Operating","Investing","Financing","Internal transfer"}.Contains(category))throw new ArgumentException("Invalid flow category");Execute("INSERT INTO flow_tags(voucher_id,category) VALUES(@v,@c) ON DUPLICATE KEY UPDATE category=@c",("@v",voucher),("@c",category));}
}