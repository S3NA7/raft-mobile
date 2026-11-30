using System;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>
    /// Configurações do aparelho (V1-05): não vão para o save, então trocar de espaço ou começar um jogo novo não muda
    /// os controles. Cada valor é limitado, guardado na hora e avisado em <see cref="Mudou"/>. A leitura é barata
    /// (campo em memória), porque algumas são lidas todo quadro. <see cref="Gravar"/> escreve no disco: chame ao
    /// fechar a tela ou ir para o segundo plano, e não a cada passo do controle deslizante.
    /// </summary>
    public static class Configuracoes
    {
        public const float SensibilidadeMinima = 0.3f, SensibilidadeMaxima = 3f;
        public const float CampoVisaoMinimo = 65f, CampoVisaoMaximo = 85f, CampoVisaoPadrao = 73f;
        public const float BotoesMinimo = 0.8f, BotoesMaximo = 1.3f;
        public const float OpacidadeMinima = 0.35f;
        public const string Prefixo = "config_";

        private static bool carregado, pendente;
        private static float sensibilidadeOlhar, sensibilidadeMira, campoVisao, tamanhoBotoes, opacidadeBotoes, volumeGeral, volumeEfeitos;
        private static bool inverterY, balancoCamera, tremidaCamera, canhoto;

        /// <summary>Uma configuração mudou. Quem assina precisa cancelar ao ser destruído.</summary>
        public static event Action Mudou;

        public static float SensibilidadeOlhar
        {
            get { Garantir(); return sensibilidadeOlhar; }
            set => Definir(ref sensibilidadeOlhar, value, SensibilidadeMinima, SensibilidadeMaxima, 1f, "sensibilidade_olhar");
        }

        public static float SensibilidadeMira
        {
            get { Garantir(); return sensibilidadeMira; }
            set => Definir(ref sensibilidadeMira, value, SensibilidadeMinima, SensibilidadeMaxima, 1f, "sensibilidade_mira");
        }

        public static bool InverterY
        {
            get { Garantir(); return inverterY; }
            set => Definir(ref inverterY, value, "inverter_y");
        }

        /// <summary>Campo de visão vertical, em graus.</summary>
        public static float CampoVisao
        {
            get { Garantir(); return campoVisao; }
            set => Definir(ref campoVisao, value, CampoVisaoMinimo, CampoVisaoMaximo, CampoVisaoPadrao, "campo_visao");
        }

        /// <summary>Balanço ao andar e nadar e inclinação da câmera com a jangada.</summary>
        public static bool BalancoCamera
        {
            get { Garantir(); return balancoCamera; }
            set => Definir(ref balancoCamera, value, "balanco_camera");
        }

        public static bool TremidaCamera
        {
            get { Garantir(); return tremidaCamera; }
            set => Definir(ref tremidaCamera, value, "tremida_camera");
        }

        public static float TamanhoBotoes
        {
            get { Garantir(); return tamanhoBotoes; }
            set => Definir(ref tamanhoBotoes, value, BotoesMinimo, BotoesMaximo, 1f, "tamanho_botoes");
        }

        public static float OpacidadeBotoes
        {
            get { Garantir(); return opacidadeBotoes; }
            set => Definir(ref opacidadeBotoes, value, OpacidadeMinima, 1f, 1f, "opacidade_botoes");
        }

        public static bool Canhoto
        {
            get { Garantir(); return canhoto; }
            set => Definir(ref canhoto, value, "canhoto");
        }

        public static float VolumeGeral
        {
            get { Garantir(); return volumeGeral; }
            set => Definir(ref volumeGeral, value, 0f, 1f, 1f, "volume_geral");
        }

        public static float VolumeEfeitos
        {
            get { Garantir(); return volumeEfeitos; }
            set => Definir(ref volumeEfeitos, value, 0f, 1f, 1f, "volume_efeitos");
        }

        public static void RestaurarPadrao()
        {
            foreach (string chave in Chaves) PlayerPrefs.DeleteKey(Prefixo + chave);
            pendente = true;
            carregado = false;
            Garantir();
            Mudou?.Invoke();
        }

        /// <summary>Escreve no disco, se algo mudou desde a última vez.</summary>
        public static void Gravar()
        {
            if (!pendente) return;
            pendente = false;
            PlayerPrefs.Save();
        }

        /// <summary>Esquece os valores em memória e lê de novo do aparelho (como ao reabrir o jogo).</summary>
        public static void Recarregar()
        {
            carregado = false;
            Garantir();
        }

        public static readonly string[] Chaves =
        {
            "sensibilidade_olhar", "sensibilidade_mira", "inverter_y", "campo_visao", "balanco_camera", "tremida_camera",
            "tamanho_botoes", "opacidade_botoes", "canhoto", "volume_geral", "volume_efeitos",
        };

        private static void Garantir()
        {
            if (carregado) return;
            carregado = true;
            sensibilidadeOlhar = Ler("sensibilidade_olhar", 1f, SensibilidadeMinima, SensibilidadeMaxima);
            sensibilidadeMira = Ler("sensibilidade_mira", 1f, SensibilidadeMinima, SensibilidadeMaxima);
            inverterY = Ler("inverter_y", false);
            campoVisao = Ler("campo_visao", CampoVisaoPadrao, CampoVisaoMinimo, CampoVisaoMaximo);
            balancoCamera = Ler("balanco_camera", true);
            tremidaCamera = Ler("tremida_camera", true);
            tamanhoBotoes = Ler("tamanho_botoes", 1f, BotoesMinimo, BotoesMaximo);
            opacidadeBotoes = Ler("opacidade_botoes", 1f, OpacidadeMinima, 1f);
            canhoto = Ler("canhoto", false);
            volumeGeral = Ler("volume_geral", 1f, 0f, 1f);
            volumeEfeitos = Ler("volume_efeitos", 1f, 0f, 1f);
        }

        private static float Ler(string chave, float padrao, float minimo, float maximo) =>
            Limitar(PlayerPrefs.GetFloat(Prefixo + chave, padrao), minimo, maximo, padrao);

        private static bool Ler(string chave, bool padrao) => PlayerPrefs.GetInt(Prefixo + chave, padrao ? 1 : 0) != 0;

        /// <summary>Valor estragado (NaN ou infinito) vira o padrão: um deles no campo de visão apagaria a tela.</summary>
        private static float Limitar(float valor, float minimo, float maximo, float padrao) =>
            float.IsNaN(valor) || float.IsInfinity(valor) ? padrao : Mathf.Clamp(valor, minimo, maximo);

        private static void Definir(ref float campo, float valor, float minimo, float maximo, float padrao, string chave)
        {
            Garantir();
            valor = Limitar(valor, minimo, maximo, padrao);
            if (campo == valor) return;
            campo = valor;
            PlayerPrefs.SetFloat(Prefixo + chave, valor);
            pendente = true;
            Mudou?.Invoke();
        }

        private static void Definir(ref bool campo, bool valor, string chave)
        {
            Garantir();
            if (campo == valor) return;
            campo = valor;
            PlayerPrefs.SetInt(Prefixo + chave, valor ? 1 : 0);
            pendente = true;
            Mudou?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            Mudou = null;
            carregado = false;
            pendente = false;
        }
    }
}
