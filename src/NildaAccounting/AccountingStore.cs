using MySqlConnector;
using System.Diagnostics;
using System.Data;
using System.IO;
using System.Globalization;
namespace NildaAccounting;
public record Account(long Id,string Name,string Category);
public sealed partial class AccountingStore {
readonly string cs;
public AccountingStore(){
var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NILDA","Accounting");Directory.CreateDirectory(dir);
var config=Path.Combine(dir,"mysql.connection");
cs=Environment.GetEnvironmentVariable("NILDA_MYSQL")??(File.Exists(config)?File.ReadAllText(config).Trim():throw new InvalidOperationException("Configure local MySQL first. See README."));
using var db=Open();using var c=db.CreateCommand();
c.CommandText="""
CREATE TABLE IF NOT EXISTS accounts(id BIGINT AUTO_INCREMENT PRIMARY KEY,name VARCHAR(200) UNIQUE NOT NULL,category VARCHAR(20) NOT NULL CHECK(category IN ('Asset','Liability','Equity','Income','Expense')));
CREATE TABLE IF NOT EXISTS vouchers(id BIGINT AUTO_INCREMENT PRIMARY KEY,date VARCHAR(10) NOT NULL,type VARCHAR(30) NOT NULL,narration TEXT NOT NULL,debit BIGINT NOT NULL,credit BIGINT NOT NULL,paise BIGINT NOT NULL CHECK(paise>0),CHECK(debit<>credit),FOREIGN KEY(debit) REFERENCES accounts(id),FOREIGN KEY(credit) REFERENCES accounts(id));
INSERT IGNORE INTO accounts(name,category) VALUES ('Cash','Asset'),('Bank','Asset'),('Receivables','Asset'),('Payables','Liability'),('Capital','Equity'),('Sales','Income'),('Purchases','Expense'),('Office expenses','Expense'),('Output CGST','Liability'),('Output SGST','Liability'),('Output IGST','Liability'),('Output Cess','Liability'),('Input CGST pending review','Asset'),('Input SGST pending review','Asset'),('Input IGST pending review','Asset'),('Input Cess pending review','Asset');
CREATE TABLE IF NOT EXISTS journal_headers(id BIGINT AUTO_INCREMENT PRIMARY KEY,date VARCHAR(10) NOT NULL,type VARCHAR(30) NOT NULL,narration TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS journal_lines(id BIGINT AUTO_INCREMENT PRIMARY KEY,header_id BIGINT NOT NULL,account BIGINT NOT NULL,dr BIGINT NOT NULL,cr BIGINT NOT NULL,FOREIGN KEY(header_id) REFERENCES journal_headers(id),FOREIGN KEY(account) REFERENCES accounts(id),CHECK((dr>0 AND cr=0) OR (cr>0 AND dr=0)));
CREATE TABLE IF NOT EXISTS gst_documents(id BIGINT AUTO_INCREMENT PRIMARY KEY,header_id BIGINT NOT NULL UNIQUE,docdate DATE NOT NULL,direction VARCHAR(10) NOT NULL,docno VARCHAR(80) NOT NULL,gstin VARCHAR(15) NOT NULL,pos VARCHAR(2) NOT NULL,hsn VARCHAR(12) NOT NULL,classification VARCHAR(30) NOT NULL,taxable DECIMAL(18,2) NOT NULL,rate DECIMAL(7,3) NOT NULL,igst DECIMAL(18,2) NOT NULL,cgst DECIMAL(18,2) NOT NULL,sgst DECIMAL(18,2) NOT NULL,cess DECIMAL(18,2) NOT NULL,UNIQUE(direction,gstin,docno,docdate),FOREIGN KEY(header_id) REFERENCES journal_headers(id));
CREATE TABLE IF NOT EXISTS stock_moves(id BIGINT AUTO_INCREMENT PRIMARY KEY,sku VARCHAR(80) NOT NULL,item VARCHAR(200) NOT NULL,move_date DATE NOT NULL,quantity DECIMAL(18,3) NOT NULL,unit_cost DECIMAL(18,2) NOT NULL,notes VARCHAR(255) NOT NULL);
CREATE TABLE IF NOT EXISTS flow_tags(voucher_id BIGINT PRIMARY KEY,category VARCHAR(20) NOT NULL);
CREATE TABLE IF NOT EXISTS account_profiles(account BIGINT PRIMARY KEY,role_name VARCHAR(32) NOT NULL,FOREIGN KEY(account) REFERENCES accounts(id));
CREATE TABLE IF NOT EXISTS bank_clearance(voucher_id BIGINT NOT NULL,account BIGINT NOT NULL,cleared_date DATE NOT NULL,PRIMARY KEY(voucher_id,account),FOREIGN KEY(account) REFERENCES accounts(id));
CREATE TABLE IF NOT EXISTS reversal_links(original_id BIGINT PRIMARY KEY,reversal_id BIGINT NOT NULL UNIQUE);
CREATE TABLE IF NOT EXISTS gst_reviews(header_id BIGINT PRIMARY KEY,decision VARCHAR(20) NOT NULL,notes VARCHAR(500) NOT NULL,FOREIGN KEY(header_id) REFERENCES gst_documents(header_id));
CREATE TABLE IF NOT EXISTS posting_control(id INT PRIMARY KEY,locked_through VARCHAR(10) NULL);
INSERT IGNORE INTO posting_control(id,locked_through) VALUES(1,NULL);
CREATE TABLE IF NOT EXISTS audit_events(id BIGINT AUTO_INCREMENT PRIMARY KEY,occurred_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,action_name VARCHAR(40) NOT NULL,voucher_id BIGINT NULL,details TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS monthly_budgets(account BIGINT NOT NULL,month_key VARCHAR(7) NOT NULL,amount DECIMAL(18,2) NOT NULL,PRIMARY KEY(account,month_key),FOREIGN KEY(account) REFERENCES accounts(id));
CREATE TABLE IF NOT EXISTS contacts(id BIGINT AUTO_INCREMENT PRIMARY KEY,name VARCHAR(200) NOT NULL,kind VARCHAR(20) NOT NULL,gstin VARCHAR(15) NOT NULL,phone VARCHAR(50) NOT NULL,email VARCHAR(200) NOT NULL,address TEXT NOT NULL,UNIQUE(name,kind));
CREATE OR REPLACE VIEW entries AS SELECT id,date,type,narration,debit AS account,paise AS dr,0 AS cr FROM vouchers UNION ALL SELECT id,date,type,narration,credit,0,paise FROM vouchers UNION ALL SELECT -h.id,h.date,h.type,h.narration,l.account,l.dr,l.cr FROM journal_headers h JOIN journal_lines l ON h.id=l.header_id;
""";c.ExecuteNonQuery();}
MySqlConnection Open(){var db=new MySqlConnection(cs);db.Open();using var c=db.CreateCommand();c.CommandText="SET SESSION innodb_lock_wait_timeout=5;";c.ExecuteNonQuery();return db;}
public DataTable Query(string sql,params (string,object)[] args){using var db=Open();using var c=db.CreateCommand();c.CommandText=sql;foreach(var (k,v) in args)c.Parameters.AddWithValue(k,v);using var r=c.ExecuteReader();var t=new DataTable();for(int i=0;i<r.FieldCount;i++){var name=r.GetName(i);if(string.IsNullOrWhiteSpace(name))name="Column "+(i+1);var unique=name;int suffix=2;while(t.Columns.Contains(unique))unique=name+" "+suffix++;t.Columns.Add(unique,r.GetFieldType(i));}while(r.Read()){var values=new object[r.FieldCount];r.GetValues(values);t.Rows.Add(values);}return t;}
void Execute(string sql,params (string,object)[] args){using var db=Open();using var c=db.CreateCommand();c.CommandText=sql;foreach(var (k,v) in args)c.Parameters.AddWithValue(k,v);c.ExecuteNonQuery();}
public void Add(string name,string category){if(string.IsNullOrWhiteSpace(name))throw new ArgumentException("Enter account name.");Execute("INSERT INTO accounts(name,category) VALUES(@n,@c)",("@n",name.Trim()),("@c",category));}
public List<Account> Accounts()=>Query("SELECT id,name,category FROM accounts ORDER BY name").Rows.Cast<DataRow>().Select(r=>new Account(Convert.ToInt64(r[0]),(string)r[1],(string)r[2])).ToList();
public void Post(DateTime date,string type,string narration,long debit,long credit,decimal amount){ValidateSimple(debit,credit,amount);using var db=Open();using var tx=db.BeginTransaction();GuardPosting(db,tx,date);using var cmd=db.CreateCommand();cmd.Transaction=tx;cmd.CommandText="INSERT INTO vouchers(date,type,narration,debit,credit,paise) VALUES(@d,@t,@n,@a,@b,@p)";foreach(var (k,v) in new (string,object)[]{("@d",Iso(date)),("@t",type),("@n",narration),("@a",debit),("@b",credit),("@p",checked((long)(amount*100)))})cmd.Parameters.AddWithValue(k,v);cmd.ExecuteNonQuery();Audit(db,tx,"Create",cmd.LastInsertedId,"Simple voucher");tx.Commit();}
public DataTable Report(string name,long account=0)=>name switch {
"Chart of Accounts"=>Query("SELECT name AS Account,category AS Category FROM accounts ORDER BY name"),
"Trial Balance"=>Query("SELECT name AS Particulars,accounts.id AS LF,category AS Category,GREATEST(COALESCE(SUM(dr-cr),0),0)/100.0 AS Debit,GREATEST(-COALESCE(SUM(dr-cr),0),0)/100.0 AS Credit FROM accounts LEFT JOIN entries ON account=accounts.id GROUP BY accounts.id,name,category"),
"Profit & Loss"=>Query("SELECT name AS Account,category AS Category,CASE WHEN category='Income' THEN COALESCE(SUM(cr-dr),0) ELSE COALESCE(SUM(dr-cr),0) END/100.0 AS Amount FROM accounts LEFT JOIN entries ON account=accounts.id WHERE category IN ('Income','Expense') GROUP BY accounts.id"),
"Balance Sheet"=>Query("SELECT name AS Account,category AS Category,CASE WHEN category='Asset' THEN COALESCE(SUM(dr-cr),0) ELSE COALESCE(SUM(cr-dr),0) END/100.0 AS Amount FROM accounts LEFT JOIN entries ON account=accounts.id WHERE category IN ('Asset','Liability','Equity') GROUP BY accounts.id UNION ALL SELECT 'Current earnings','Equity',COALESCE(SUM(cr-dr),0)/100.0 FROM entries JOIN accounts ON account=accounts.id WHERE category IN ('Income','Expense')"),
"Vouchers"=>Query("SELECT id AS Voucher,CONCAT(IF(id>0,'V-','J-'),ABS(id)) AS Number,date AS Date,type AS Type,SUM(dr)/100.0 AS Amount,narration AS Narration FROM entries GROUP BY id,date,type,narration ORDER BY date DESC,id DESC"),
_=>Query("SELECT date AS Date,entries.id AS Voucher,type AS Type,name AS Account,dr/100.0 AS Debit,cr/100.0 AS Credit,narration AS Narration FROM entries JOIN accounts ON account=accounts.id WHERE (@mode='Day Book' OR (@mode='Cash Book' AND name='Cash') OR (@mode='Bank Book' AND name='Bank') OR (@mode='General Ledger' AND account=@a)) ORDER BY date,entries.id",("@mode",name),("@a",account))};
public void Backup(string path){var b=new MySqlConnectionStringBuilder(cs);var exe=Environment.GetEnvironmentVariable("NILDA_MYSQLDUMP")??FindMysqlTool("mysqldump.exe");var p=new ProcessStartInfo(exe){UseShellExecute=false,RedirectStandardError=true,CreateNoWindow=true};foreach(var a in new[]{"--host="+b.Server,"--port="+b.Port,"--user="+b.UserID,"--single-transaction","--no-tablespaces","--result-file="+path,b.Database})p.ArgumentList.Add(a);p.Environment["MYSQL_PWD"]=b.Password;using var process=Process.Start(p)??throw new InvalidOperationException("Cannot start mysqldump");var error=process.StandardError.ReadToEnd();process.WaitForExit();if(process.ExitCode!=0)throw new InvalidOperationException(error);}
}