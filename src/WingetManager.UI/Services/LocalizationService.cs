using System.Globalization;
using Microsoft.Windows.ApplicationModel.Resources;

namespace WingetManager.UI.Services;

public interface ILocalizationService
{
    string CurrentLanguage { get; }
    string GetString(string resourceKey);
    string GetString(string resourceKey, params object[] args);
}

/// <summary>
/// Provides localized strings loaded from Resources.resw with fallback to en-US.
/// Works in both packaged and unpackaged WinUI 3 environments.
/// </summary>
public sealed class LocalizationService : ILocalizationService
{
    private readonly ResourceLoader? _resourceLoader;
    private readonly ResourceMap? _resourceMap;
    private readonly ResourceContext? _resourceContext;

    public string CurrentLanguage { get; private set; } = "en-US";

    public LocalizationService()
    {
        try
        {
            var resourceManager = new ResourceManager();
            _resourceMap = resourceManager.MainResourceMap;
            _resourceContext = resourceManager.CreateResourceContext();
            _resourceLoader = new ResourceLoader();
            CurrentLanguage = CultureInfo.CurrentUICulture.Name;
        }
        catch
        {
            // Fallback for design-time or unit-test environments
        }
    }

    public string GetString(string resourceKey)
    {
        if (string.IsNullOrWhiteSpace(resourceKey))
            return string.Empty;

        try
        {
            if (_resourceLoader != null)
            {
                var val = _resourceLoader.GetString(resourceKey);
                if (!string.IsNullOrEmpty(val))
                    return val;
            }

            if (_resourceMap != null && _resourceContext != null)
            {
                var candidate = _resourceMap.TryGetValue($"Resources/{resourceKey}", _resourceContext);
                if (candidate != null && !string.IsNullOrEmpty(candidate.ValueAsString))
                {
                    return candidate.ValueAsString;
                }
            }
        }
        catch
        {
            // Ignore and fall through to key fallback
        }

        return FallbackStrings.Get(resourceKey, CurrentLanguage);
    }

    public string GetString(string resourceKey, params object[] args)
    {
        var template = GetString(resourceKey);
        try
        {
            return string.Format(CultureInfo.CurrentCulture, template, args);
        }
        catch
        {
            return template;
        }
    }
}

/// <summary>
/// Embedded fallback dictionary ensuring essential strings are never blank even if resw is missing.
/// </summary>
public static class FallbackStrings
{
    private static readonly Dictionary<string, (string En, string Pt)> Cache = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AppTitle"] = ("Winget Manager", "Gerenciador Winget"),
        ["NavApps"] = ("Apps", "Aplicativos"),
        ["NavDiscover"] = ("Discover", "Descobrir"),
        ["NavSettings"] = ("Settings", "Configurações"),
        ["FilterUpdates"] = ("Updates", "Atualizações"),
        ["FilterAll"] = ("All", "Todos"),
        ["FilterProtected"] = ("Protected", "Protegidos"),
        ["SearchPlaceholder"] = ("Search installed apps...", "Pesquisar aplicativos instalados..."),
        ["CheckUpdates"] = ("Check updates", "Verificar atualizações"),
        ["CheckingUpdates"] = ("Checking for updates...", "Verificando atualizações..."),
        ["UpdateAll"] = ("Update all ({0})", "Atualizar todos ({0})"),
        ["AllUpToDate"] = ("All {0} apps are up to date", "Todos os {0} aplicativos estão atualizados"),
        ["AllUpToDateSubtitle"] = ("Checked {0} · No updates pending", "Verificado {0} · Nenhuma atualização pendente"),
        ["NoAppsFound"] = ("No apps found", "Nenhum aplicativo encontrado"),
        ["NoAppsFoundSubtitle"] = ("No installed apps match your current search or filter.", "Nenhum aplicativo instalado corresponde à sua pesquisa ou filtro."),
        ["UpdatingTraySummary"] = ("Updating {0} of {1} · click to expand", "Atualizando {0} de {1} · clique para expandir"),
        ["UpdatingTraySummaryExpanded"] = ("Updating {0} of {1} · click to collapse", "Atualizando {0} de {1} · clique para recolher"),
        ["UpdatesCompletedSummary"] = ("{0} update(s) completed", "{0} atualização(ões) concluída(s)"),
        ["UpdatesFailedSummary"] = ("{0} update(s) failed", "{0} atualização(ões) falharam"),
        ["NoActiveUpdates"] = ("No active updates", "Nenhuma atualização ativa"),
        ["SelectedCountBar"] = ("{0} selected", "{0} selecionados"),
        ["UpdateSelected"] = ("Update selected", "Atualizar selecionados"),
        ["ClearSelection"] = ("Clear", "Limpar"),
        ["SortByName"] = ("Name", "Nome"),
        ["SortByVersion"] = ("Version", "Versão"),
        ["SortBySource"] = ("Source", "Origem"),
        ["GroupNone"] = ("None", "Nenhum"),
        ["GroupStatus"] = ("By Status", "Por Status"),
        ["GroupUpdates"] = ("Updates Available", "Atualizações Disponíveis"),
        ["GroupUpToDate"] = ("Up to Date", "Atualizados"),
        ["GroupProtected"] = ("Protected", "Protegidos"),
        ["MajorUpdateBadge"] = ("Major update", "Atualização maior"),
        ["PreviewBadge"] = ("Preview", "Prévia"),
        ["PinnedBadge"] = ("Pinned", "Fixado"),
        ["ExcludedBadge"] = ("Excluded", "Excluído"),
        ["VersionsInstalledBadge"] = ("{0} versions installed", "{0} versões instaladas"),
        ["Waiting"] = ("Waiting…", "Aguardando…"),
        ["Downloading"] = ("Downloading…", "Baixando…"),
        ["Installing"] = ("Installing…", "Instalando…"),
        ["Updated"] = ("Updated", "Atualizado"),
        ["UpdatedTo"] = ("Updated to {0}", "Atualizado para {0}"),
        ["Retry"] = ("Retry", "Tentar novamente"),
        ["Details"] = ("Details", "Detalhes"),
        ["Update"] = ("Update", "Atualizar"),
        ["PinVersion"] = ("Pin Version", "Fixar Versão"),
        ["UnpinVersion"] = ("Unpin", "Desafixar"),
        ["ExcludeApp"] = ("Exclude", "Excluir"),
        ["IncludeApp"] = ("Include", "Incluir"),
        ["RemoveOlderVersions"] = ("Remove older version(s)…", "Remover versão(ões) anterior(es)…"),
        ["CopyPackageId"] = ("Copy Package ID", "Copiar ID do Pacote"),
        ["ActiveUpgrades"] = ("Active Upgrades", "Atualizações Ativas"),
        ["CancelAll"] = ("Cancel All", "Cancelar Tudo"),
        ["ClearCompleted"] = ("Clear Finished", "Limpar Concluídos"),
        ["Cancel"] = ("Cancel", "Cancelar"),
        ["Dismiss"] = ("Dismiss", "Dispensar"),
    };

    public static string Get(string key, string language)
    {
        if (Cache.TryGetValue(key, out var pair))
        {
            return language.StartsWith("pt", StringComparison.OrdinalIgnoreCase) ? pair.Pt : pair.En;
        }
        return key;
    }
}
