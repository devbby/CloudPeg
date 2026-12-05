namespace CloudPeg.Domain.Model.CodecArguments;

public class ScaleVaapiCodecArgument : IScaleCodecArgument
{
    private string _argument;
    public int Width { get; set; }
    public int Height { get; set; }
    

    public string Type { get; set; } = "scale_vaapi";

    public string Argument
    {
        get => GetScaledArgument();
        set {}
    }

    public ScaleVaapiCodecArgument(int width, int height)
    {
        Width = width;
        Height = height;
        _argument = $"-vf format=nv12,hwupload";
    }

    public ScaleVaapiCodecArgument()
    {
        _argument = $"-vf format=nv12,hwupload";
    }
    
    public string GetScaledArgument()
    {
        return _argument + $",scale_vaapi=w={Width}:h={Height}";
    }
    
    public string GetScalelessArgument()
    {
        var arg = ""+ _argument;
        return arg
            .Replace($",scale_vaapi=w={Width}:h={Height}", "")
            .Replace($"scale_vaapi=w={Width}:h={Height},","");
    }

   
}