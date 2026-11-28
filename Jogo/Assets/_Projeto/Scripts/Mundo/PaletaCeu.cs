using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>As cores de um momento do dia (céu, luz, ambiente, nuvens e água).</summary>
    public struct MomentoDoDia
    {
        public float hora; // 0 = meia-noite, 0,25 = nascer do sol, 0,5 = meio-dia, 0,75 = pôr do sol
        public Color ceuTopo, ceuMeio, ceuHorizonte;
        public Color luzCor;
        public float luzIntensidade;
        public Color ambienteCeu, ambienteHorizonte, ambienteChao;
        public Color solDisco, solBrilhoCor;
        public float solBrilho;
        public Color nuvemClara, nuvemSombra;
        public float nuvemCobertura;
        public float estrelas;
        public Color aguaRasa, aguaFunda;
    }

    /// <summary>
    /// Paleta dos seis momentos do dia (P1-02, seção 4.2 do plano): madrugada, manhã, meio-dia, tarde,
    /// pôr do sol e noite. O <see cref="CicloDia"/> mistura os dois momentos vizinhos da hora atual.
    /// Regras da direção de arte: nada de cinza sujo; o pôr do sol é laranja, rosa e roxo, e o mar
    /// fica azul-lilás (nunca verde); a noite é azulada e legível (nunca preta).
    /// </summary>
    public static class PaletaCeu
    {
        private static Color C(string hex) => ColorUtility.TryParseHtmlString(hex, out Color cor) ? cor : Color.magenta;

        // Valores escolhidos em linear, guardados em sRGB como o restante da paleta.
        // Só roda na inicialização: RenderSettings e CicloDia.Cor fazem a conversão na aplicação.
        private static Color DeLinear(float r, float g, float b) => new Color(r, g, b, 1f).gamma;

        private static MomentoDoDia Noite(float hora) => new MomentoDoDia
        {
            hora = hora,
            ceuTopo = C("#08112E"), ceuMeio = C("#142350"), ceuHorizonte = C("#243C6E"),
            luzCor = C("#9FB8FF"), luzIntensidade = 0.45f,
            ambienteCeu = C("#2A3C6E"), ambienteHorizonte = C("#22365F"), ambienteChao = C("#0E1834"),
            solDisco = C("#FFFFFF"), solBrilhoCor = C("#000000"), solBrilho = 0f,
            nuvemClara = C("#26345A"), nuvemSombra = C("#101832"), nuvemCobertura = 0.3f,
            estrelas = 1f,
            aguaRasa = C("#1C3E70"), aguaFunda = C("#071433"),
        };

        /// <summary>Os momentos em ordem de hora. A noite aparece duas vezes para "segurar" a madrugada escura.</summary>
        private static readonly MomentoDoDia[] Momentos =
        {
            Noite(0.12f),
            new MomentoDoDia // madrugada: o sol ainda não nasceu, o horizonte fica rosado
            {
                hora = 0.22f,
                ceuTopo = C("#1F3270"), ceuMeio = C("#5A5A9E"), ceuHorizonte = C("#E8A0A0"),
                luzCor = C("#9FB0E8"), luzIntensidade = 0.3f,
                ambienteCeu = C("#4A5A90"), ambienteHorizonte = C("#8A7A9A"), ambienteChao = C("#1E2E50"),
                solDisco = C("#FFD0A0"), solBrilhoCor = C("#FF9A80"), solBrilho = 0.6f,
                nuvemClara = C("#F0B0B8"), nuvemSombra = C("#5A5288"), nuvemCobertura = 0.35f,
                estrelas = 0.45f,
                aguaRasa = C("#4A6FA8"), aguaFunda = C("#1A2A5C"),
            },
            new MomentoDoDia // manhã: luz dourada e horizonte creme
            {
                hora = 0.31f,
                ceuTopo = C("#3D8FD8"), ceuMeio = C("#86C3EC"), ceuHorizonte = C("#F2E0C4"),
                luzCor = C("#FFE6C2"), luzIntensidade = 1.0f,
                ambienteCeu = C("#A5C8EA"), ambienteHorizonte = C("#D8D2C2"), ambienteChao = C("#3E6E80"),
                solDisco = C("#FFF2D8"), solBrilhoCor = C("#FFD9A0"), solBrilho = 0.45f,
                nuvemClara = C("#FFF8EE"), nuvemSombra = C("#C6C2E0"), nuvemCobertura = 0.3f,
                estrelas = 0f,
                aguaRasa = C("#3FC6D2"), aguaFunda = C("#0E5C9C"),
            },
            new MomentoDoDia // meio-dia: a paleta base do plano (céu #2FA8E8 → #9BE7F5, mar #3FD3D0 → #0B5C9C)
            {
                hora = 0.5f,
                ceuTopo = C("#2FA8E8"), ceuMeio = C("#6CCDF2"), ceuHorizonte = C("#BDF0F8"),
                luzCor = C("#FFF6E6"), luzIntensidade = 1.2f,
                ambienteCeu = C("#9ED2F2"), ambienteHorizonte = C("#A6DCE4"), ambienteChao = C("#3A7E8C"),
                solDisco = C("#FFFFF4"), solBrilhoCor = C("#FFF4D6"), solBrilho = 0.35f,
                nuvemClara = C("#FFFFFF"), nuvemSombra = C("#C0D8F0"), nuvemCobertura = 0.28f,
                estrelas = 0f,
                aguaRasa = C("#3FD3D0"), aguaFunda = C("#0B5C9C"),
            },
            new MomentoDoDia // tarde
            {
                hora = 0.66f,
                ceuTopo = C("#2B98DE"), ceuMeio = C("#78C6EE"), ceuHorizonte = C("#D4EEF0"),
                luzCor = C("#FFEBCC"), luzIntensidade = 1.1f,
                ambienteCeu = C("#9ACBEB"), ambienteHorizonte = C("#BCD8D8"), ambienteChao = C("#3A7484"),
                solDisco = C("#FFF6E0"), solBrilhoCor = C("#FFE4B0"), solBrilho = 0.4f,
                nuvemClara = C("#FFF8EE"), nuvemSombra = C("#BCCAE6"), nuvemCobertura = 0.32f,
                estrelas = 0f,
                aguaRasa = C("#3CCAD0"), aguaFunda = C("#0C5896"),
            },
            new MomentoDoDia // pôr do sol: laranja, rosa e roxo (#FF9A4D, #FF6F6F, #7A5CC9); mar azul-lilás
            {
                hora = 0.75f,
                ceuTopo = C("#4A55A8"), ceuMeio = C("#C27AB6"), ceuHorizonte = C("#FFA27A"),
                luzCor = C("#FF9A5C"), luzIntensidade = 0.85f,
                // M1-08: preenchimento roxo-azulado nas faces sem sol, inclusive voltadas para baixo.
                ambienteCeu = DeLinear(0.40f, 0.36f, 0.58f),
                ambienteHorizonte = DeLinear(0.46f, 0.44f, 0.62f), ambienteChao = DeLinear(0.18f, 0.20f, 0.32f),
                solDisco = C("#FFE0B0"), solBrilhoCor = C("#FF7A4A"), solBrilho = 0.9f,
                nuvemClara = C("#FFB48A"), nuvemSombra = C("#7E5A9E"), nuvemCobertura = 0.36f,
                estrelas = 0.05f,
                aguaRasa = C("#77758D"), aguaFunda = C("#141842"),
            },
            Noite(0.85f),
        };

        /// <summary>Tempestade (P1-06): céu pesado azul-acinzentado. Misturado por cima da hora atual.</summary>
        public static readonly MomentoDoDia Tempestade = new MomentoDoDia
        {
            ceuTopo = C("#3E4A64"), ceuMeio = C("#5A6884"), ceuHorizonte = C("#7E8EA6"),
            luzCor = C("#C8D4E8"), luzIntensidade = 0.45f,
            ambienteCeu = C("#64789A"), ambienteHorizonte = C("#72849E"), ambienteChao = C("#26364C"),
            solDisco = C("#FFFFFF"), solBrilhoCor = C("#000000"), solBrilho = 0f,
            // M1-11: mantém o peso da tempestade sem uma barriga quase preta sobre a neblina.
            nuvemClara = C("#626F88"), nuvemSombra = C("#3C4962"), nuvemCobertura = 0.9f,
            estrelas = 0f,
            aguaRasa = C("#2C6680"), aguaFunda = C("#0E263C"),
        };

        /// <summary>Escurece só o RGB (o alfa fica 1: a neblina e o fundo da câmera usam a cor inteira).</summary>
        private static Color Escurecer(Color cor, float fator) => new Color(cor.r * fator, cor.g * fator, cor.b * fator, cor.a);

        /// <summary>As cores da hora (0 a 1), misturando os dois momentos vizinhos (dá a volta na meia-noite).</summary>
        public static MomentoDoDia Avaliar(float hora)
        {
            hora = Mathf.Repeat(hora, 1f);
            int n = Momentos.Length;
            for (int i = 0; i < n; i++)
            {
                MomentoDoDia a = Momentos[i];
                MomentoDoDia b = Momentos[(i + 1) % n];
                float inicio = a.hora;
                float fim = b.hora > inicio ? b.hora : b.hora + 1f;
                float h = hora >= inicio ? hora : hora + 1f;
                if (h >= inicio && h <= fim)
                {
                    float t = Mathf.SmoothStep(0f, 1f, (h - inicio) / Mathf.Max(0.0001f, fim - inicio));
                    MomentoDoDia resultado = Misturar(a, b, t);
                    resultado.hora = hora; // a mistura entre 0,85 e 0,12 daria uma hora errada
                    return resultado;
                }
            }
            return Momentos[0];
        }

        public static MomentoDoDia Misturar(in MomentoDoDia a, in MomentoDoDia b, float t)
        {
            return new MomentoDoDia
            {
                hora = Mathf.Lerp(a.hora, b.hora, t),
                ceuTopo = Color.Lerp(a.ceuTopo, b.ceuTopo, t),
                ceuMeio = Color.Lerp(a.ceuMeio, b.ceuMeio, t),
                ceuHorizonte = Color.Lerp(a.ceuHorizonte, b.ceuHorizonte, t),
                luzCor = Color.Lerp(a.luzCor, b.luzCor, t),
                luzIntensidade = Mathf.Lerp(a.luzIntensidade, b.luzIntensidade, t),
                ambienteCeu = Color.Lerp(a.ambienteCeu, b.ambienteCeu, t),
                ambienteHorizonte = Color.Lerp(a.ambienteHorizonte, b.ambienteHorizonte, t),
                ambienteChao = Color.Lerp(a.ambienteChao, b.ambienteChao, t),
                solDisco = Color.Lerp(a.solDisco, b.solDisco, t),
                solBrilhoCor = Color.Lerp(a.solBrilhoCor, b.solBrilhoCor, t),
                solBrilho = Mathf.Lerp(a.solBrilho, b.solBrilho, t),
                nuvemClara = Color.Lerp(a.nuvemClara, b.nuvemClara, t),
                nuvemSombra = Color.Lerp(a.nuvemSombra, b.nuvemSombra, t),
                nuvemCobertura = Mathf.Lerp(a.nuvemCobertura, b.nuvemCobertura, t),
                estrelas = Mathf.Lerp(a.estrelas, b.estrelas, t),
                aguaRasa = Color.Lerp(a.aguaRasa, b.aguaRasa, t),
                aguaFunda = Color.Lerp(a.aguaFunda, b.aguaFunda, t),
            };
        }

        /// <summary>
        /// Põe a tempestade por cima da hora. À noite a tempestade também escurece
        /// (<paramref name="claridade"/> = 0 de noite, 1 de dia), para não "acender" o céu de madrugada.
        /// </summary>
        public static MomentoDoDia ComTempestade(in MomentoDoDia hora, float intensidade, float claridade)
        {
            if (intensidade <= 0f) return hora;
            MomentoDoDia tempestade = Tempestade;
            float escuro = Mathf.Lerp(0.3f, 1f, claridade);
            tempestade.ceuTopo = Escurecer(tempestade.ceuTopo, escuro);
            tempestade.ceuMeio = Escurecer(tempestade.ceuMeio, escuro);
            tempestade.ceuHorizonte = Escurecer(tempestade.ceuHorizonte, escuro);
            tempestade.ambienteCeu = Escurecer(tempestade.ambienteCeu, escuro);
            tempestade.ambienteHorizonte = Escurecer(tempestade.ambienteHorizonte, escuro);
            tempestade.ambienteChao = Escurecer(tempestade.ambienteChao, escuro);
            tempestade.nuvemClara = Escurecer(tempestade.nuvemClara, escuro);
            tempestade.nuvemSombra = Escurecer(tempestade.nuvemSombra, escuro);
            tempestade.aguaRasa = Escurecer(tempestade.aguaRasa, escuro);
            tempestade.aguaFunda = Escurecer(tempestade.aguaFunda, escuro);
            tempestade.luzCor = Color.Lerp(hora.luzCor, tempestade.luzCor, 0.7f);
            tempestade.luzIntensidade = hora.luzIntensidade * 0.45f;
            tempestade.hora = hora.hora;
            MomentoDoDia resultado = Misturar(hora, tempestade, intensidade);
            resultado.estrelas = hora.estrelas * (1f - intensidade);
            return resultado;
        }
    }
}
