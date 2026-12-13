using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Sobreposição da pausa. Usa a mesma entrada e a mesma moldura do menu inicial.</summary>
[DisallowMultipleComponent]
public sealed class PauseMenuUI : MonoBehaviour
{
    static readonly Vector2 TamanhoPainel = new Vector2(460f, 450f);
    static readonly Color Ciano = new Color(0.27f, 0.84f, 1f);
    static readonly Color Dourado = new Color(1f, 0.69f, 0.24f);
    GameManager jogo;
    RectTransform raiz, areaSegura, painel;
    Button retomar, menuInicial, opcoes, voltar;
    Text titulo;
    Slider volumeEfeitos, volumeMusica;
    Text textoVolumeEfeitos, textoVolumeMusica;
    Font fonte;

    void Start()
    {
        jogo = GetComponent<GameManager>();
        fonte = EstiloUI.Fonte;
        raiz = NovoRect("Menu de pausa", transform);
        Canvas canvas = raiz.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 80;
        raiz.gameObject.AddComponent<GraphicRaycaster>();
        var escala = raiz.gameObject.AddComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1280f, 720f);
        escala.matchWidthOrHeight = 0.5f;

        var fundo = NovoRect("Fundo da pausa", raiz);
        Preencher(fundo);
        fundo.gameObject.AddComponent<Image>().color = new Color(0.009f, 0.014f, 0.027f, 0.55f);
        areaSegura = NovoRect("Área segura", raiz);
        Preencher(areaSegura);
        painel = NovoRect("Painel da pausa", areaSegura);
        painel.sizeDelta = TamanhoPainel;
        var moldura = painel.gameObject.AddComponent<NeonMenuGraphic>();
        moldura.color = new Color(0.21f, 0.49f, 0.72f);
        moldura.Configurar(new Color(0.022f, 0.033f, 0.062f, 0.94f), 1.6f, 0.075f);
        moldura.raycastTarget = false;

        titulo = CriarTexto("PAUSADO", painel, 33);
        titulo.rectTransform.anchoredPosition = new Vector2(0f, 180f);
        titulo.rectTransform.sizeDelta = new Vector2(350f, 52f);

        textoVolumeEfeitos = CriarTexto("VOLUME DOS EFEITOS", painel, 17);
        textoVolumeEfeitos.rectTransform.anchoredPosition = new Vector2(0f, 15f);
        textoVolumeEfeitos.rectTransform.sizeDelta = new Vector2(360f, 26f);
        volumeEfeitos = CriarSlider("Volume dos efeitos");
        volumeEfeitos.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -19f);
        volumeEfeitos.SetValueWithoutNotify(Mathf.Clamp01(PlayerPrefs.GetFloat("VolumeEfeitos", 1f)));
        AtualizarTextoVolumeEfeitos(volumeEfeitos.value);
        volumeEfeitos.onValueChanged.AddListener(AplicarVolumeEfeitos);

        textoVolumeMusica = CriarTexto("VOLUME DA MÚSICA", painel, 17);
        textoVolumeMusica.rectTransform.anchoredPosition = new Vector2(0f, 112f);
        textoVolumeMusica.rectTransform.sizeDelta = new Vector2(360f, 26f);
        volumeMusica = CriarSlider("Volume da música");
        volumeMusica.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 78f);
        volumeMusica.SetValueWithoutNotify(Mathf.Clamp01(PlayerPrefs.GetFloat("VolumeMusica", 0.8f)));
        AtualizarTextoVolumeMusica(volumeMusica.value);
        volumeMusica.onValueChanged.AddListener(AplicarVolumeMusica);

        Color fundoBotao = new Color(0.037f, 0.073f, 0.112f, 0.98f);
        retomar = CriarBotao("RETOMAR", 72f, Dourado, new Color(0.25f, 0.13f, 0.045f, 0.98f));
        opcoes = CriarBotao("OPÇÕES", 0f, Ciano, fundoBotao);
        menuInicial = CriarBotao("MENU INICIAL", -72f, Ciano, fundoBotao);
        voltar = CriarBotao("VOLTAR", -112f, Ciano, fundoBotao);
        retomar.onClick.AddListener(jogo.RetomarPartida);
        opcoes.onClick.AddListener(() => MostrarOpcoes(true));
        voltar.onClick.AddListener(() => MostrarOpcoes(false));
        menuInicial.onClick.AddListener(jogo.VoltarAoMenu);
        NavegacaoVertical(retomar, menuInicial, opcoes);
        NavegacaoVertical(opcoes, retomar, menuInicial);
        NavegacaoVertical(menuInicial, opcoes, retomar);
        NavegacaoVertical(volumeMusica, voltar, volumeEfeitos);
        NavegacaoVertical(volumeEfeitos, volumeMusica, voltar);
        NavegacaoVertical(voltar, volumeEfeitos, volumeMusica);
        raiz.gameObject.SetActive(false);
        AtualizarVisibilidade();
    }

    void Update()
    {
        if (raiz == null || !raiz.gameObject.activeSelf || jogo.Estado != EstadoJogo.Pausado) return;
        Keyboard teclado = Keyboard.current;
        if (teclado == null) return;
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
        {
            if (voltar.gameObject.activeSelf) volumeMusica.Select();
            else retomar.Select();
        }
        if (!teclado.spaceKey.wasPressedThisFrame) return;
        GameObject selecionado = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (retomar.gameObject.activeSelf && (selecionado == null || selecionado == retomar.gameObject)) jogo.RetomarPartida();
    }

    void LateUpdate()
    {
        if (raiz == null) return;
        AtualizarVisibilidade();
        if (!raiz.gameObject.activeSelf) return;

        Rect segura = Screen.safeArea;
        float largura = Mathf.Max(1f, Screen.width), altura = Mathf.Max(1f, Screen.height);
        if (segura.width < 1f || segura.height < 1f) segura = new Rect(0f, 0f, largura, altura);
        areaSegura.anchorMin = new Vector2(segura.xMin / largura, segura.yMin / altura);
        areaSegura.anchorMax = new Vector2(segura.xMax / largura, segura.yMax / altura);
        float ajuste = Mathf.Min(areaSegura.rect.width * 0.90f / TamanhoPainel.x,
            areaSegura.rect.height * 0.90f / TamanhoPainel.y);
        painel.localScale = Vector3.one * Mathf.Clamp(ajuste, 0.01f, 1f);
    }

    void AtualizarVisibilidade()
    {
        bool mostrar = jogo.Estado == EstadoJogo.Pausado;
        if (raiz.gameObject.activeSelf == mostrar) return;
        if (!mostrar) LimparSelecao();
        raiz.gameObject.SetActive(mostrar);
        if (mostrar)
        {
            MostrarOpcoes(false);
            retomar.Select();
        }
    }

    static void NavegacaoVertical(Selectable item, Selectable acima, Selectable abaixo)
    {
        item.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = acima, selectOnDown = abaixo };
    }

    void MostrarOpcoes(bool abrir)
    {
        titulo.text = abrir ? "OPÇÕES" : "PAUSADO";
        retomar.gameObject.SetActive(!abrir);
        opcoes.gameObject.SetActive(!abrir);
        menuInicial.gameObject.SetActive(!abrir);
        voltar.gameObject.SetActive(abrir);
        textoVolumeMusica.gameObject.SetActive(abrir);
        volumeMusica.gameObject.SetActive(abrir);
        textoVolumeEfeitos.gameObject.SetActive(abrir);
        volumeEfeitos.gameObject.SetActive(abrir);
        if (abrir)
        {
            volumeMusica.SetValueWithoutNotify(jogo.VolumeMusica);
            volumeEfeitos.SetValueWithoutNotify(GameManager.VolumeEfeitos);
            AtualizarTextoVolumeMusica(volumeMusica.value);
            AtualizarTextoVolumeEfeitos(volumeEfeitos.value);
            volumeMusica.Select();
        }
        else opcoes.Select();
    }

    Slider CriarSlider(string nome)
    {
        RectTransform rect = NovoRect(nome, painel);
        rect.sizeDelta = new Vector2(330f, 28f);
        var slider = rect.gameObject.AddComponent<Slider>();
        Image trilho = rect.gameObject.AddComponent<Image>();
        trilho.color = new Color(0.04f, 0.09f, 0.15f);
        trilho.raycastTarget = false;
        var area = NovoRect("Área de preenchimento", rect);
        Preencher(area);
        area.offsetMin = new Vector2(8f, 7f);
        area.offsetMax = new Vector2(-8f, -7f);
        Image preenchimento = area.gameObject.AddComponent<Image>();
        preenchimento.color = Ciano;
        Preencher(preenchimento.rectTransform);
        slider.fillRect = preenchimento.rectTransform;
        var areaControle = NovoRect("Área do controle", rect);
        Preencher(areaControle);
        areaControle.offsetMin = new Vector2(8f, 0f);
        areaControle.offsetMax = new Vector2(-8f, 0f);
        var controle = NovoRect("Controle do volume", areaControle);
        controle.sizeDelta = new Vector2(16f, 28f);
        Image imagemControle = controle.gameObject.AddComponent<Image>();
        imagemControle.color = Color.white;
        slider.handleRect = controle;
        slider.targetGraphic = imagemControle;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.direction = Slider.Direction.LeftToRight;
        return slider;
    }

    void AplicarVolumeEfeitos(float valor)
    {
        jogo.DefinirVolumeEfeitos(valor);
        AtualizarTextoVolumeEfeitos(valor);
    }

    void AtualizarTextoVolumeEfeitos(float valor)
    {
        textoVolumeEfeitos.text = "VOLUME DOS EFEITOS  " + Mathf.RoundToInt(Mathf.Clamp01(valor) * 100f) + "%";
    }

    void AplicarVolumeMusica(float valor)
    {
        jogo.DefinirVolumeMusica(valor);
        AtualizarTextoVolumeMusica(valor);
    }

    void AtualizarTextoVolumeMusica(float valor)
    {
        textoVolumeMusica.text = "VOLUME DA MÚSICA  " + Mathf.RoundToInt(Mathf.Clamp01(valor) * 100f) + "%";
    }

    Button CriarBotao(string nome, float y, Color cor, Color fundo)
    {
        RectTransform rect = NovoRect(nome, painel);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(326f, 54f);
        var moldura = rect.gameObject.AddComponent<NeonMenuGraphic>();
        moldura.Configurar(fundo, 2f, 0.24f);
        var botao = rect.gameObject.AddComponent<Button>();
        botao.targetGraphic = moldura;
        botao.colors = new ColorBlock
        {
            normalColor = Color.Lerp(cor, Color.black, 0.20f),
            highlightedColor = Color.Lerp(cor, Color.white, 0.50f),
            pressedColor = Color.white,
            selectedColor = Color.Lerp(cor, Color.white, 0.22f),
            disabledColor = Color.gray,
            colorMultiplier = 1f,
            fadeDuration = 0.12f
        };
        MenuButtonLabel.Criar(rect, nome, 22, new Color(0.93f, 0.97f, 1f));
        ConfigurarSonsMenu(botao, nome == "VOLTAR" ? 1 : 2);
    void ConfigurarSonsMenu(Button botao, int tipo)
    {
        var eventos = botao.gameObject.AddComponent<EventTrigger>();
        var passar = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        passar.callback.AddListener(_ => jogo.SomHoverMenu());
        eventos.triggers.Add(passar);
        var selecionar = new EventTrigger.Entry { eventID = EventTriggerType.Select };
        selecionar.callback.AddListener(_ => jogo.SomHoverMenu());
        eventos.triggers.Add(selecionar);
        botao.onClick.AddListener(tipo == 1 ? jogo.SomVoltarMenu : jogo.SomConfirmarMenu);
    }

        return botao;
    }

    Text CriarTexto(string nome, Transform pai, int tamanho)
    {
        var texto = NovoRect(nome, pai).gameObject.AddComponent<Text>();
        texto.text = nome;
        texto.font = fonte;
        texto.fontSize = tamanho;
        texto.fontStyle = FontStyle.Bold;
        texto.alignment = TextAnchor.MiddleCenter;
        texto.color = new Color(0.93f, 0.97f, 1f);
        texto.raycastTarget = false;
        return texto;
    }

    void LimparSelecao()
    {
        var eventos = EventSystem.current;
        if (eventos == null) return;
        GameObject selecionado = eventos.currentSelectedGameObject;
        if (selecionado != null && selecionado.transform.IsChildOf(raiz))
            eventos.SetSelectedGameObject(null);
    }

    static RectTransform NovoRect(string nome, Transform pai)
    {
        var rect = new GameObject(nome, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(pai, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        return rect;
    }

    static void Preencher(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    void OnDisable()
    {
        if (raiz == null) return;
        LimparSelecao();
        raiz.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (raiz != null) Destroy(raiz.gameObject);
    }
}
