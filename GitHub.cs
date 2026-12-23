using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using Microsoft.Win32;
using Windows.Data.Json;

// Cómo ha acabado lo último que se ha subido a GitHub: sus pruebas y lo que publica desde ahí, como Vercel.
// Lo pregunta el programa "gh" con su propia sesión: aquí no se guarda ninguna clave
partial class Notch
{
    class Subida { public string Repo, Commit, Estado, Enlace; }

    // Solo la última de cada uno de los ocho repositorios más recientes
    const string PreguntaGitHub = "query={viewer{repositories(first:8,ownerAffiliations:OWNER,orderBy:{field:PUSHED_AT,direction:DESC}){nodes{name defaultBranchRef{target{... on Commit{oid commitUrl statusCheckRollup{state}}}}}}}}";
    bool conGitHub = (int)(Registry.GetValue(ClaveNotch, "GitHub", 0) ?? 0) == 1, mirandoGitHub;
    DateTime proximoGitHub;
    Dictionary<string, Subida> subidas; // null: todavía no se ha mirado

    void PrepararGitHub()
    {
        var opcion = El<MenuItem>("GitHub");
        opcion.IsChecked = conGitHub;
        opcion.Click += (o, e) => { conGitHub = opcion.IsChecked; Registry.SetValue(ClaveNotch, "GitHub", conGitHub ? 1 : 0); subidas = null; proximoGitHub = DateTime.MinValue; };
    }

    async void MirarGitHub()
    {
        if (!conGitHub || mirandoGitHub || DateTime.Now < proximoGitHub) return;
        mirandoGitHub = true;
        proximoGitHub = DateTime.Now.AddMinutes(10); // sin internet o sin sesión: no insistir
        try
        {
            var ahora = LeerSubidas(await Task.Run(() => PreguntarGh()));
            var acabada = subidas == null ? null : ahora.FirstOrDefault(s => HaAcabado(subidas, s));
            // Si no hay sitio para contarlo, no se apunta: vuelve a salir la próxima vez
            if (acabada == null || Avisar("github", Mal(acabada) ? "\uEA39" : "\uE73E", acabada.Repo, Mal(acabada) ? Idioma.Tr("Lo último que has subido ha fallado") : Idioma.Tr("Subido y comprobado"), -1, null, Mal(acabada) ? 10 : 5, () => Process.Start(acabada.Enlace)))
            {
                if (subidas == null) subidas = ahora.ToDictionary(s => s.Repo);
                else foreach (var s in ahora) if (s == acabada || !HaAcabado(subidas, s)) subidas[s.Repo] = s; // de una en una
            }
            // Con algo en marcha o por contar se mira más seguido
            proximoGitHub = DateTime.Now.AddSeconds(ahora.Any(s => EnMarcha(s) || HaAcabado(subidas ?? new Dictionary<string, Subida>(), s)) ? 30 : enchufado ? 120 : 300);
        }
        catch (Win32Exception) { proximoGitHub = DateTime.Now.AddHours(1); } // no está instalado
        catch (Exception) { }
        finally { mirandoGitHub = false; }
    }

    static bool EnMarcha(Subida s) { return s.Estado == "PENDING" || s.Estado == "EXPECTED"; }
    static bool Mal(Subida s) { return s.Estado == "FAILURE" || s.Estado == "ERROR"; }

    static bool HaAcabado(Dictionary<string, Subida> antes, Subida s)
    {
        Subida a;
        if (s.Estado == "" || EnMarcha(s) || !antes.TryGetValue(s.Repo, out a)) return false;
        return a.Commit != s.Commit || EnMarcha(a) || a.Estado == "";
    }

    static string PreguntarGh()
    {
        var info = new ProcessStartInfo("gh", "api graphql -f \"" + PreguntaGitHub + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
        using (var p = Process.Start(info))
        {
            var texto = p.StandardOutput.ReadToEndAsync();
            if (!p.WaitForExit(20000)) { p.Kill(); throw new TimeoutException(); }
            return texto.Result;
        }
    }

    static List<Subida> LeerSubidas(string texto)
    {
        var lista = new List<Subida>();
        foreach (var x in JsonObject.Parse(texto).GetNamedObject("data").GetNamedObject("viewer").GetNamedObject("repositories").GetNamedArray("nodes"))
        {
            var repo = x.GetObject();
            if (repo["defaultBranchRef"].ValueType != JsonValueType.Object) continue; // vacío
            var c = repo.GetNamedObject("defaultBranchRef").GetNamedObject("target");
            lista.Add(new Subida { Repo = repo.GetNamedString("name"), Commit = c.GetNamedString("oid"), Enlace = c.GetNamedString("commitUrl"), Estado = c["statusCheckRollup"].ValueType == JsonValueType.Object ? c.GetNamedObject("statusCheckRollup").GetNamedString("state") : "" });
        }
        return lista;
    }

    static bool PruebaGitHub()
    {
        Func<string, string, Subida> s = (commit, estado) => new Subida { Repo = "r", Commit = commit, Estado = estado };
        Func<Subida, Subida, bool> acaba = (a, b) => HaAcabado(new Dictionary<string, Subida> { { "r", a } }, b);
        var leidas = LeerSubidas("{\"data\":{\"viewer\":{\"repositories\":{\"nodes\":[{\"name\":\"vacio\",\"defaultBranchRef\":null},{\"name\":\"a\",\"defaultBranchRef\":{\"target\":{\"oid\":\"1\",\"commitUrl\":\"u\",\"statusCheckRollup\":null}}},{\"name\":\"b\",\"defaultBranchRef\":{\"target\":{\"oid\":\"2\",\"commitUrl\":\"u\",\"statusCheckRollup\":{\"state\":\"FAILURE\"}}}}]}}}}");
        return acaba(s("1", "PENDING"), s("1", "SUCCESS")) && acaba(s("1", "SUCCESS"), s("2", "FAILURE")) && acaba(s("1", ""), s("1", "ERROR"))
            && !acaba(s("1", "SUCCESS"), s("1", "SUCCESS")) && !acaba(s("1", "SUCCESS"), s("2", "PENDING")) && !acaba(s("1", "SUCCESS"), s("2", ""))
            && leidas.Count == 2 && leidas[0].Estado == "" && Mal(leidas[1]);
    }
}
