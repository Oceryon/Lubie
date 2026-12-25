using Android.Content;
using Android.Database.Sqlite;
using Thymos.Coeur;

namespace Thymos.Mobile;

/// <summary>Le carnet dans la base SQLite d'Android, au fond du dossier privé de l'appli.</summary>
internal sealed class StockageSqlite(Context contexte) : SQLiteOpenHelper(contexte, "thymos.db", null, 1), IStockage
{
    public override void OnCreate(SQLiteDatabase? db) =>
        db!.ExecSQL("CREATE TABLE fiches (genre TEXT NOT NULL, id TEXT NOT NULL, json TEXT NOT NULL, PRIMARY KEY (genre, id))");

    public override void OnUpgrade(SQLiteDatabase? db, int oldVersion, int newVersion) { }

    public Task<IReadOnlyList<Ligne>> LireTout() => Task.Run<IReadOnlyList<Ligne>>(() =>
    {
        var lignes = new List<Ligne>();
        using var curseur = ReadableDatabase!.RawQuery("SELECT genre, id, json FROM fiches", null)!;
        while (curseur.MoveToNext())
            lignes.Add(new Ligne(curseur.GetString(0)!, curseur.GetString(1)!, curseur.GetString(2)!));
        return lignes;
    });

    public Task Ecrire(IReadOnlyList<Ligne> lignes) => Ecrire(lignes, vider: false);

    public Task Remplacer(IReadOnlyList<Ligne> lignes) => Ecrire(lignes, vider: true);

    private Task Ecrire(IReadOnlyList<Ligne> lignes, bool vider) => Task.Run(() =>
    {
        var db = WritableDatabase!;
        db.BeginTransaction();
        try
        {
            if (vider) db.ExecSQL("DELETE FROM fiches");
            using var ajout = db.CompileStatement("INSERT OR REPLACE INTO fiches (genre, id, json) VALUES (?, ?, ?)")!;
            foreach (var l in lignes)
            {
                ajout.BindString(1, l.Genre);
                ajout.BindString(2, l.Id);
                ajout.BindString(3, l.Json);
                ajout.ExecuteInsert();
            }
            db.SetTransactionSuccessful();
        }
        finally { db.EndTransaction(); }
    });
}
