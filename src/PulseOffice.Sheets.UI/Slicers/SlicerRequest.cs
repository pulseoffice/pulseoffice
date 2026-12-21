using PulseOffice.UI.Controls.Slicers;

namespace PulseOffice.Sheets.UI;

public enum SlicerChoice { Replace, Toggle, Extend }

public sealed record SlicerRequest(PlacedObject Placed, SlicerPart Part, int First, int Last, SlicerChoice Choice);
