using System.Collections.ObjectModel;
using PlantLite.Core.Model;

namespace PlantLite.App.ViewModels;

/// <summary>A row of the hierarchy tree.</summary>
public sealed class ElementNode : ObservableObject
{
    private bool _isExpanded;
    private bool _isSelected;

    public ElementNode(PlantElement element, ElementNode? parent)
    {
        Element = element;
        Parent = parent;
        _isExpanded = element.Kind is ElementKind.Site or ElementKind.Zone;
        foreach (var child in element.Children)
        {
            Children.Add(new ElementNode(child, this));
        }
    }

    public PlantElement Element { get; }

    public ElementNode? Parent { get; }

    public ObservableCollection<ElementNode> Children { get; } = [];

    public string Code => Element.Kind.Code();

    public string Name => Element.Name;

    public string? Description => Element.Description;

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public IEnumerable<ElementNode> DescendantsAndSelf() =>
        Children.SelectMany(c => c.DescendantsAndSelf()).Prepend(this);
}
