// Aba Experimental e janela sem borda: liga e desliga recursos pelos .ini dos plugins (plano v0.1, seção 4).
using System;
using System.Collections.Generic;
using System.IO;

namespace FB27Launcher
{
    class OpcaoIni
    {
        public string Texto, Arquivo, Secao, Chave; public bool Padrao;
        public string Depende; // chave de outra opção que precisa estar ligada
        public string Caminho { get { return Jogo.Em(Arquivo); } }
        public bool Existe { get { return File.Exists(Caminho); } }
        public bool Ligada { get { return new Ini(Caminho).Ler(Secao, Chave, Padrao ? "1" : "0").Trim() != "0"; } }
        public void Gravar(bool v) { var i = new Ini(Caminho); i.Por(Secao, Chave, v ? "1" : "0"); i.Gravar(); }
    }

    static class Experimental
    {
        public static readonly List<OpcaoIni> Opcoes = new List<OpcaoIni>
        {
            new OpcaoIni { Texto = "var",       Arquivo = @"plugins\FB27Rules.ini",      Secao = "VAR",        Chave = "EnableVar",                Padrao = false },
            new OpcaoIni { Texto = "var_cenas", Arquivo = @"plugins\FB27Rules.ini",      Secao = "VAR",        Chave = "VarCinematicExperimental", Padrao = false, Depende = "var" },
            new OpcaoIni { Texto = "torcida",   Arquivo = @"plugins\FB27Crowd.ini",      Secao = "FB27Crowd",  Chave = "Enabled",                  Padrao = true },
            new OpcaoIni { Texto = "narracao",  Arquivo = @"plugins\FB27Commentary.ini", Secao = "Commentary", Chave = "Enabled",                  Padrao = true },
            new OpcaoIni { Texto = "placas",    Arquivo = @"plugins\FB27Adboards.ini",   Secao = "Adboards",   Chave = "Enabled",                  Padrao = true },
            new OpcaoIni { Texto = "tecnicos",  Arquivo = @"plugins\FB14Coaches.ini",    Secao = "Coaches",    Chave = "Enabled",                  Padrao = true },
        };

        // Janela sem borda: o plugin BorderlessMode.asi ligado (.asi) ou desligado (.asi.off), junto com FULLSCREEN=0.
        static string Borderless { get { return Jogo.Em(@"plugins\BorderlessMode.asi"); } }
        public static bool BorderlessExiste { get { return File.Exists(Borderless) || File.Exists(Borderless + ".off"); } }
        public static bool BorderlessLigado { get { return File.Exists(Borderless); } }
        public static void GravarBorderless(bool v)
        {
            if (v && File.Exists(Borderless + ".off")) { if (File.Exists(Borderless)) File.Delete(Borderless + ".off"); else File.Move(Borderless + ".off", Borderless); }
            if (!v && File.Exists(Borderless)) { if (File.Exists(Borderless + ".off")) File.Delete(Borderless + ".off"); File.Move(Borderless, Borderless + ".off"); }
        }

        // Vulkan (DXVK): copia o d3d9.dll do DXVK para a pasta Game; desligar remove só se for o mesmo arquivo.
        static string DxvkOrigem { get { return Jogo.Em(@"mods\f14_dvk\dxvk-3.1.1\x32\d3d9.dll"); } }
        static string DxvkDestino { get { return Jogo.Em("d3d9.dll"); } }
        public static bool DxvkDisponivel { get { return File.Exists(DxvkOrigem); } }
        public static bool DxvkLigado
        {
            get { return File.Exists(DxvkDestino) && DxvkDisponivel && Atualizador.Sha256(DxvkDestino) == Atualizador.Sha256(DxvkOrigem); }
        }
        public static void GravarDxvk(bool v)
        {
            if (v && DxvkDisponivel && !DxvkLigado)
            {
                if (File.Exists(DxvkDestino)) throw new IOException(Textos.F("Já existe outro d3d9.dll na pasta do jogo. Nada foi trocado."));
                File.Copy(DxvkOrigem, DxvkDestino);
            }
            if (!v && DxvkLigado) File.Delete(DxvkDestino);
        }
    }
}
