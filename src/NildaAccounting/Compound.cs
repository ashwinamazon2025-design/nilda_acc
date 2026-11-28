using MySqlConnector;
using System.Globalization;
namespace NildaAccounting;
public record Posting(long Account,decimal Debit,decimal Credit);
public sealed partial class AccountingStore {
public void PostCompound(DateTime date,string type,string narration,IEnumerable<Posting> postings)=>PostCompoundCore(date,type,narration,postings,null);
internal void PostCompoundCore(DateTime date,string type,string narration,IEnumerable<Posting> postings,Action<MySqlConnection,MySqlTransaction,long>? extra){
var lines=postings.ToArray();
if(lines.Length<2||lines.Any(x=>x.Debit<0||x.Credit<0||(x.Debit>0)==(x.Credit>0)||decimal.Round(x.Debit,2)!=x.Debit||decimal.Round(x.Credit,2)!=x.Credit)||lines.Sum(x=>x.Debit)!=lines.Sum(x=>x.Credit))throw new ArgumentException("Journal must contain balanced, positive debit and credit lines.");
using var db=Open();using var tx=db.BeginTransaction();GuardPosting(db,tx,date);using var cmd=db.CreateCommand();cmd.Transaction=tx;
cmd.CommandText="INSERT INTO journal_headers(date,type,narration) VALUES(@d,@t,@n)";
cmd.Parameters.AddWithValue("@d",date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));cmd.Parameters.AddWithValue("@t",type);cmd.Parameters.AddWithValue("@n",narration);cmd.ExecuteNonQuery();var id=cmd.LastInsertedId;
foreach(var line in lines){cmd.Parameters.Clear();cmd.CommandText="INSERT INTO journal_lines(header_id,account,dr,cr) VALUES(@h,@a,@d,@c)";cmd.Parameters.AddWithValue("@h",id);cmd.Parameters.AddWithValue("@a",line.Account);cmd.Parameters.AddWithValue("@d",checked((long)(line.Debit*100)));cmd.Parameters.AddWithValue("@c",checked((long)(line.Credit*100)));cmd.ExecuteNonQuery();}extra?.Invoke(db,tx,id);Audit(db,tx,"Create",-id,"Compound voucher");tx.Commit();
}
}