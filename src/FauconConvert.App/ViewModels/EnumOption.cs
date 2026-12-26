namespace FauconConvert.App.ViewModels;

/// <summary>Une valeur d'énumération avec son libellé en français, pour
/// remplir un ComboBox sans écrire de convertisseur (DisplayMemberPath /
/// SelectedValuePath).</summary>
public sealed record EnumOption<T>(T Value, string Label);
