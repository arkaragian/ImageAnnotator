using System.Collections.Generic;
using System.Text;
using TikzImageAnnotator.Models;

namespace TikzImageAnnotator.Tikz;

/// <summary>
/// Generates a complete TikZ picture snippet for an image and its annotations.
/// </summary>
public class CodeGenerator {
    public required string ImagePath { get; set; }
    public required List<IAnnotation> Annotations { get; set; }

    /// <summary>
    /// Builds the TikZ code block containing the base image node and all annotation commands.
    /// </summary>
    /// <returns>The generated TikZ code as a string.</returns>
    public string GenerateCode() {
        StringBuilder builder = new();
        _ = builder.Append("\\begin{tikzpicture}").AppendLine();
        _ = builder.Append("  \\node[anchor=south west,inner sep=0] (image) at (0,0) { \\includegraphics[width=\\textwidth]{")
            .Append(ImagePath)
            .AppendLine("}};");

        if (Annotations.Count > 0) {
            _ = builder.Append("  \\begin{scope}[x={(image.south east)},y={(image.north west)}]").AppendLine();
            foreach (IAnnotation annotation in Annotations) {
                _ = builder.Append(annotation.ToCode(indentation: 4)).AppendLine();
            }

            _ = builder.Append("  \\end{scope}").AppendLine();
        }

        _ = builder.Append("\\end{tikzpicture}%").AppendLine();
        string code = builder.ToString();
        return code;
    }
}
