$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null=[Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime]
$null=[Windows.Media.Editing.MediaClip,Windows.Media.Editing,ContentType=WindowsRuntime]
$null=[Windows.Media.Editing.MediaComposition,Windows.Media.Editing,ContentType=WindowsRuntime]
$null=[Windows.Graphics.Imaging.ImageStream,Windows.Graphics.Imaging,ContentType=WindowsRuntime]
$op=[System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {$_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'} | Select-Object -First 1
function AwaitOp($asyncOp,[type]$rt){$task=$op.MakeGenericMethod($rt).Invoke($null,@($asyncOp));$task.Wait();return $task.Result}
$path='C:\Users\G2320\Videos\レコーディング 2026-12-03 115930.mp4'
$file=AwaitOp ([Windows.Storage.StorageFile]::GetFileFromPathAsync($path)) ([Windows.Storage.StorageFile])
$clip=AwaitOp ([Windows.Media.Editing.MediaClip]::CreateFromFileAsync($file)) ([Windows.Media.Editing.MediaClip])
$composition=New-Object Windows.Media.Editing.MediaComposition
$composition.Clips.Add($clip)
$dur=$clip.OriginalDuration.TotalSeconds
$prop=$clip.GetVideoEncodingProperties()
Write-Output "duration $dur resolution $($prop.Width)x$($prop.Height) fps $($prop.FrameRate.Numerator)/$($prop.FrameRate.Denominator)"
$folder='C:/Users/G2320/UnityGame_sotusei/prototype/work/.gallop_review_mx6ywrbu_ref'
[void][IO.Directory]::CreateDirectory($folder)
$count=[math]::Min(96,[math]::Ceiling($dur*24))
for($i=0;$i -lt $count;$i++){
 $secs=($i+.2)*$dur/$count
 $pic=AwaitOp ($composition.GetThumbnailAsync([timespan]::FromSeconds($secs),[int]$prop.Width,[int]$prop.Height,[Windows.Media.Editing.VideoFramePrecision]::NearestFrame)) ([Windows.Graphics.Imaging.ImageStream])
 $stream=[System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($pic)
 $outfile=[IO.File]::Create([IO.Path]::Combine($folder,('ref_{0:000}.jpg' -f $i)))
 $stream.CopyTo($outfile)
 $outfile.Dispose();$stream.Dispose()
}
Write-Output "frames $count"

