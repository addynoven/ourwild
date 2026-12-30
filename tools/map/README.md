# The map, without Unity

    dotnet run -c Release --project tools/map -- bay /tmp/bay.png
    dotnet run -c Release --project tools/map -- valley /tmp/valley.png --seen 75
    dotnet run -c Release --project tools/map -- my-world.wild /tmp/my.png --time

The drawing is `Features/World/Map` (no Unity types), the same code the game has; this only adds the
lettering and writes the PNG. `Program.cs` lists the options. It needs the .NET 10 SDK and, the first
time, SkiaSharp (MIT) from NuGet. The fonts in `fonts/` are Fraunces and Figtree, both under the SIL
Open Font License (texts beside them).

## In the game

```cs
var options = new MapOptions { Names = world.Names, Seen = (x, z) => ... };
MapPainter.Fit(world, options);        // optional: frame the painted part, not the whole world
var painter = new MapPainter(world, options);
painter.Paint();                       // Pixels: RGBA, top row first
PixelRect r = painter.Update(area);    // while a brush paints
painter.Relabel();                     // at the stroke's end: names, then Labels
```

`Labels` hold the words only; set them as `Program.Letter` does.
