package dev.shaderlyn.rider

import com.intellij.DynamicBundle
import com.intellij.openapi.components.BaseState
import com.intellij.openapi.components.Service
import com.intellij.openapi.components.SimplePersistentStateComponent
import com.intellij.openapi.components.State
import com.intellij.openapi.components.Storage
import com.intellij.openapi.components.service
import com.intellij.openapi.fileChooser.FileChooserDescriptorFactory
import com.intellij.openapi.options.BoundConfigurable
import com.intellij.openapi.project.ProjectManager
import com.intellij.platform.lsp.api.LspClientManager
import com.intellij.ui.dsl.builder.AlignX
import com.intellij.ui.dsl.builder.bindItem
import com.intellij.ui.dsl.builder.bindText
import com.intellij.ui.dsl.builder.panel
import com.intellij.ui.dsl.listCellRenderer.textListCellRenderer
import java.util.Locale

/**
 * Shaderlyn の設定 (Rider 全体で共通。リポジトリのファイルには書かない)。
 */
@Service(Service.Level.APP)
@State(name = "ShaderlynSettings", storages = [Storage("shaderlyn.xml")])
internal class ShaderlynSettings : SimplePersistentStateComponent<ShaderlynSettings.Values>(Values()) {
    internal class Values : BaseState() {
        /** 起動する言語サーバーの実行ファイル。空の場合は、プラグインに同梱したものを使う。 */
        var serverPath by string("")

        /** 言語サーバーへ渡す表示言語 (`auto` / `en` / `ja`)。 */
        var locale by string("auto")
    }

    companion object {
        fun getInstance(): ShaderlynSettings = service()
    }
}

internal fun normalizeLocaleSetting(value: String?): String =
    when (value?.trim()?.lowercase(Locale.ROOT)) {
        "en" -> "en"
        "ja" -> "ja"
        else -> "auto"
    }

/**
 * 言語サーバーの `initializationOptions.locale` へ渡す言語タグを決める。
 */
internal fun resolveLocale(configured: String?, ideLocale: Locale = DynamicBundle.getLocale()): String =
    when (normalizeLocaleSetting(configured)) {
        "en" -> "en"
        "ja" -> "ja"
        else -> ideLocale.toLanguageTag()
    }

/**
 * 設定の画面 (Settings > Tools > Shaderlyn)。
 *
 * 実行ファイルや表示言語を変更すると、開いているプロジェクトの言語サーバーを起動し直す。
 */
internal class ShaderlynConfigurable : BoundConfigurable(ShaderlynBundle.message("settings.displayName")) {
    private var serverPath: String = ShaderlynSettings.getInstance().state.serverPath.orEmpty()
    private var locale: String = normalizeLocaleSetting(ShaderlynSettings.getInstance().state.locale)

    override fun createPanel() = panel {
        group(ShaderlynBundle.message("settings.group.languageServer")) {
            row(ShaderlynBundle.message("settings.serverPath.label")) {
                textFieldWithBrowseButton(
                    FileChooserDescriptorFactory.singleFile()
                        .withTitle(ShaderlynBundle.message("settings.serverPath.browseTitle")),
                )
                    .bindText(::serverPath)
                    .align(AlignX.FILL)
                    .comment(ShaderlynBundle.message("settings.serverPath.comment"))
            }
            row(ShaderlynBundle.message("settings.locale.label")) {
                comboBox(
                    listOf("auto", "en", "ja"),
                    textListCellRenderer { value ->
                        when (value) {
                            "en" -> ShaderlynBundle.message("settings.locale.en")
                            "ja" -> ShaderlynBundle.message("settings.locale.ja")
                            else -> ShaderlynBundle.message("settings.locale.auto")
                        }
                    },
                )
                    .bindItem(getter = { locale }, setter = { locale = it ?: "auto" })
                    .comment(ShaderlynBundle.message("settings.locale.comment"))
            }
        }
    }

    override fun reset() {
        val state = ShaderlynSettings.getInstance().state
        serverPath = state.serverPath.orEmpty()
        locale = normalizeLocaleSetting(state.locale)
        super.reset()
    }

    override fun apply() {
        super.apply()
        val settings = ShaderlynSettings.getInstance().state
        val trimmedPath = serverPath.trim()
        val normalizedLocale = normalizeLocaleSetting(locale)
        val changed = settings.serverPath.orEmpty() != trimmedPath ||
            normalizeLocaleSetting(settings.locale) != normalizedLocale
        settings.serverPath = trimmedPath
        settings.locale = normalizedLocale

        if (changed) {
            for (project in ProjectManager.getInstance().openProjects) {
                LspClientManager.getInstance(project).stopAndRestartClientsIfNeeded(ShaderlynLspIntegrationProvider::class.java)
            }
        }
    }
}
