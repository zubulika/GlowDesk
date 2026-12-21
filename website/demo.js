const hills = document.querySelector('#hills');
const colors = ['#c07d96','#925e89','#664d81','#414477','#283864','#152449'];
colors.forEach((color,i)=>{
  let d='M0 660';
  for(let x=0;x<=640;x++){
    const slope=(i%2 ? x : 640-x)/640;
    let y=373+i*47-145*slope**2;
    for(let j=1;j<=7;j++) y+=32/2**(j-1)*Math.sin(x*2**j/159+i*7+j);
    d+='L'+x+' '+y.toFixed(1);
  }
  const ridge=document.createElementNS('http://www.w3.org/2000/svg','path');
  ridge.setAttribute('d',d+'L640 660Z');
  ridge.setAttribute('fill',color);
  hills.append(ridge);
});
const level=document.querySelector('#level');
function preview(){
  const n=level.valueAsNumber;
  document.querySelector('output').value=n+'%';
  document.querySelector('.art').style.filter='brightness('+(0.22+n*.011)+')';
  level.style.setProperty('--fill','calc('+n+'% + '+(18-.36*n)+'px)');
}
level.addEventListener('input',preview);
preview();
