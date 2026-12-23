package dev.shaderlyn.rider

import com.intellij.DynamicBundle
import org.jetbrains.annotations.NonNls
import org.jetbrains.annotations.PropertyKey

@NonNls
private const val BUNDLE = "messages.ShaderlynBundle"

/**
 * Rider プラグインの UI 文字列を、IDE の表示言語に合わせて返すリソースバンドル。
 */
internal object ShaderlynBundle {
    private val instance = DynamicBundle(ShaderlynBundle::class.java, BUNDLE)

    fun message(@PropertyKey(resourceBundle = BUNDLE) key: String, vararg params: Any): String =
        instance.getMessage(key, *params)
}
