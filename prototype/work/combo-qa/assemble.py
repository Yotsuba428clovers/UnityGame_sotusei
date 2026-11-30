from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
p=Path(__file__).parent
tags=(p/'frames.txt').read_text().splitlines()
running=False;tail=0;frames=[];tiles=[]
states={'Light1':'1段目　横斬り','Light2':'2段目　返し斬り','Light3':'3段目　斬り上げ'}
font=ImageFont.truetype('C:/Windows/Fonts/meiryo.ttc',16)
for tag in tags:
    state=tag.split('-')[1]
    if state!='None': running=True
    elif running:
        tail+=1
        if tail>4: break
    frame=Image.open(p/'frames'/f'{tag}.jpg').convert('RGB')
    out=Image.new('RGB',(640,430),(18,22,28))
    out.paste(frame,(0,30))
    draw=ImageDraw.Draw(out)
    draw.text((12,2),states.get(state,'構え'),font=font,fill=(250,250,250))
    draw.text((535,2),'F → F → F',font=font,fill=(180,211,230))
    frames.append(out)
    if (state,len(tiles)) in [('Light1',0),('Light2',1),('Light3',2)]:
        tiles.append(out)
frames[0].save(p/'unitychan-combo.gif',save_all=True,append_images=frames[1:],duration=[100]+[44]*(len(frames)-2)+[550],optimize=True,loop=0)
review=Image.new('RGB',(200*6,135*((len(frames)+5)//6)), (18,22,28))
for i,f in enumerate(frames):review.paste(f.resize((200,135)),(200*(i%6),135*(i//6)))
review.save(p/'review.jpg',quality=88)
